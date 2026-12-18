# GmToUnity Devlog

---

## 2026-12-19 — Phase 2 고도화 (검증 · 리팩토링 · 실전 호환성 강화)

### 목표
1차 구현체(Phase 1~3 스캐폴딩)를 점검하고, 실전 GameMaker Studio 2(`.yyp`) 프로젝트 변환이 안정적으로 동작하도록 **드라이런 파이프라인 구축, Desktop UI 구조 개선, GMS2 파서 강화, 트랜스파일러·Unity Bridge 연동 안정화**를 단계별로 진행했다.

---

### 사전 점검 및 환경 구축
- [TODO.md](TODO.md), [README.md](README.md) 점검 결과 미구현 핵심 항목으로 `Room/Instance Creation Code` 트랜스파일 연동, `GmBehaviour`/`GmRuntime` API 동기화, 오프라인 드라이런 모드 부재를 확인했다.
- 로컬 환경에 `.NET 8.0.18` 런타임만 있고 SDK가 설치되어 있지 않아 `Microsoft.DotNet.SDK.8` (`8.0.428`)을 `winget`으로 설치하고 `dotnet restore`를 수행했다.
- **베이스라인 결과:** `GmToUnity.sln` 빌드 경고 0 / 오류 0, `GmToUnity.Core.Tests` **30/30 통과**

---

### Step 1 — Mock(Dry-Run) 파이프라인 & 룸 부트스트래퍼 연동
외부 LLM API 호출 없이도 `파싱 → IR → 트랜스파일 → Roslyn 검증 → Unity Export` 전체 파이프라인을 결정론적으로 검증할 수 있도록 보강했다.

- **Mock 트랜스파일러 추가:** `LlmProviderKind.Mock`, `MockLlmTranspiler`, `LlmTranspilerFactory` 분기 추가
- **CLI 드라이런 옵션:** `GmToUnity.Cli`에 `--dry-run`, `--provider mock`, `--no-room-code` 옵션 추가
- **Room / Instance Creation Code 연동:** `RoomIr` 및 `GmRoomIrDto`에 `UnityBootstrapperClassName` / `GeneratedCreationCodeCSharp`를 추가하고, `SelfHealingTranspilationPipeline.TranspileRoomCreationCodeAsync` 및 `UnityPackageExporter` 출력에 연결
- **누락 부모 오브젝트 폴백:** `ParentObjectName`이 프로젝트 내에 없을 경우 존재하지 않는 클래스를 상속해 컴파일 실패하지 않도록 `GmBehaviour`로 폴백 처리
- **발견한 버그 수정:**
  - `GmlPromptBuilder`가 `protected override void DrawSelf()`를 안내하지만 `GmBehaviour.DrawSelf()`에 `virtual` 키워드가 빠져 있어 드라이런 중 `CS0506` 오류가 발생했다. `protected virtual void DrawSelf()`로 수정해 해결했다.
- **검증:** 단위 테스트 **32/32 통과**, `SampleGms2Game.yyp --dry-run` **5/5 Roslyn 검증 통과** (시도 1회, 스텁 0개)

---

### Step 2 — `MainWindowViewModel` 리팩토링 (Desktop UI)
808줄까지 비대해진 `MainWindowViewModel.cs`를 단일 책임 원칙에 따라 3개의 서브 ViewModel과 경량 루트 코디네이터로 분리했다.

- `TranspileSettingsViewModel`: PPU, 설정 패널 토글, LLM 프로바이더(`Gemini` / `OpenAI-Compatible` / `Mock`), Endpoint/Model/API Key, `MaxRepairAttempts`, `UnityManagedDllDir`
- `ProjectExplorerViewModel`: 리소스 트리, 노드/오브젝트/스크립트/이벤트 선택, GML/IR 뷰어, 좌우 비교 C# 에디터 및 Roslyn 결과 표시
  - 미변환 항목을 단순 조회할 때 플레이스홀더 스텁이 `GeneratedCSharpCode`에 역저장되던 부작용을 `_suppressCodeWriteBack` 플래그로 차단했다.
- `TranspileProgressViewModel`: 선택/전체 변환(`includeRoomCreationCode: true`), 취소, 단건 Roslyn 검증, 진행률(`ProgressBar` + 텍스트), 실시간 로그
- `MainWindow.axaml`: 컴파일드 바인딩(`AvaloniaUseCompiledBindingsByDefault=true`)을 `Settings.*`, `Explorer.*`, `Progress.*` 경로로 정리하고 하단 상태바에 진행률 바를 추가했다.
- `.gitignore`에 Avalonia 빌드 캐시(`.avalonia-build-tasks/`)를 추가했다.
- **검증:** 컴파일드 바인딩 포함 전체 빌드 경고 0 / 오류 0, 테스트 **32/32 통과**

---

### Step 3 — GMS2 파서(`GmsProjectLoader.cs`) 실전 호환성 강화
실제 GMS2 2.3+ / GameMaker 2024+ `.yy` 파일에서 자주 발생하는 누락 필드 및 엣지 케이스를 안전하게 처리하도록 보강했다.

- **레이어 파싱 확장:** `GMRTileLayer`(타일셋 ID, 그리드 크기, 64비트 타일 플래그 데이터, 오프셋 변환), `GMRBackgroundLayer`(타일링·스트레치·스크롤 속도·애니메이션 FPS), `GMRAssetLayer`(스프라이트 그래픽 에셋), 중첩 `GMRFolderLayer` 재귀 파싱(`ParseRoomLayer`) 지원
- **의존성 그래프 확장:** `DependencyGraphBuilder`에 `UsesTileset`, `UsesAssetSprite` 엣지 추가
- **충돌 마스크 및 PPU 변환:** `CoordinateConverter.GmsSpriteBboxToUnityCollider(...)`를 추가하고 `GmsSprite.Bbox*`를 `int?`로 변경해 누락 시 전체 이미지 범위로 폴백하고 역전된 BBox는 1px로 클램프하도록 방어했다.
- **예외 방어:** JSON 명시적 `null` 배열/항목(`Resources`, `RoomOrderNodes`, `Frames`, `Properties`, `EventList`, `Layers`, `Instances`, `Assets`, `SubLayers`), `colour: null`, 빈/공백 `.gml` 이벤트 파일, 손상된 `.yy`(`JsonException` 발생 시 경고 기록 후 계속 진행) 방어
- **검증:** `CoordinateConverterTests` 5건, `GmsProjectLoaderTests` 3건 추가 → 전체 **40/40 통과**

---

### Step 4 — 트랜스파일러 및 Unity Bridge 연동 안정화
생성된 C# 스크립트와 Unity 에디터 브릿지가 실제 Unity 2022.3 LTS / Unity 6 환경에서 오류 없이 컴파일·임포트되도록 정합성을 맞췄다.

- **Runtime API & 프롬프트 동기화:**
  - `GmBehaviour`의 `SetVelocity`, `GetVelocity`, `PlaceMeeting<T>`, `InstanceCreateLayer<T>`, `InstanceCreateDepth<T>`, `InstanceDestroy`를 `public`으로 승격해 정적 `Script` 클래스에서도 호출 가능하도록 수정
  - `GmRuntime`에 `InstanceNearest<T>(float x, float y)` 및 `AudioPlaySound(AudioSource?, AudioClip?, float volume = 1f)` 추가
  - `GmlPromptBuilder` 시스템 프롬프트에 위 시그니처와 Room Bootstrapper 작성 규칙을 동기화
- **`UnityEngineStubSource` 확장:** Roslyn 오탐을 줄이기 위해 `Tilemap` 계열, `Grid`, `Animator`/`AnimationClip`, `AudioSource`/`AudioClip`, `Collider2D` 계열, `Rigidbody2D`(`bodyType`, `linearDamping`, `ForceMode2D`, `RigidbodyConstraints2D`), `Camera`, 코루틴, `Object.DestroyImmediate`, `UnityEngine.UI`, `JsonUtility`, `Application`, `PlayerPrefs` 추가
- **`GmToUnityImporter` / `GmToUnityIrModels` 안정화:**
  - `EditorApplication.isCompiling` 컴파일 중 임포트 가드 추가
  - 스프라이트 임포트 전 `AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport)` 선행 호출
  - `ImportSprites`를 2패스(`try/finally`로 `StartAssetEditing`/`StopAssetEditing` 균형 보장 → 동기 `Refresh()` → `LoadAssetAtPath<Sprite>()`) 구조로 개선
  - `mipmapEnabled = false`, `PrefabUtility.SaveAsPrefabAsset(..., out savedSuccess)` 확인, `unityBootstrapperClassName` 룸 부트스트래퍼 부착, 빌드 씬 중복 방지, 역전 BBox 클램프 및 `ResolveGeneratedComponentType` 예외 방어 추가
- **발견한 사항:** `Object.DestroyImmediate`가 `UnityEngineStubSource`에 누락되어 있었고, `ProjectIrSerializer`의 `WhenWritingNull` 정책으로 인해 `spriteName == null`인 `obj_entity`는 JSON 키가 생략된다는 점을 테스트로 확인·보완했다.
- **검증:**
  - Unity 2022.3 LTS / Unity 6 각각에 대해 C# 9 엄격 모드로 Runtime + Editor 브릿지 전체 시맨틱 컴파일 테스트 통과
  - `GmToUnity.Core.Tests` **46/46 통과**
  - 최종 `SampleGms2Game.yyp --dry-run` **5/5 Roslyn 검증 통과**

---

### 결과 요약
| 항목 | 베이스라인 | 완료 후 |
|---|---|---|
| 빌드 경고 / 오류 | 0 / 0 | 0 / 0 |
| 단위 테스트 (`GmToUnity.Core.Tests`) | 30 / 30 | **46 / 46** |
| CLI 드라이런 (`SampleGms2Game.yyp`) | 미지원 | **5 / 5 통과 (시도 1회)** |
| Unity 2022.3 / Unity 6 브릿지 시맨틱 컴파일 | 구문 검사만 수행 | **전체 시맨틱 컴파일 통과** |

---

### 남은 작업 / 다음 단계
- 실제 **Unity 에디터(2022.3 LTS / Unity 6)**에서 내보낸 번들 실임포트 검증
- 실제 **Gemini / Ollama(로컬 LLM)** API 연동 테스트 및 Self-Healing 성공률 측정
- Avalonia 데스크톱 GUI 수동 UI/UX 점검
- `TODO.md` 후속 항목: `.gml` 해시 기반 증분 변환 캐시, Desktop 설정 영속화, 멀티 프레임 스프라이트 애니메이션(`.anim`/`AnimatorController`) 자동 생성, GitHub Actions CI 워크플로우 추가
