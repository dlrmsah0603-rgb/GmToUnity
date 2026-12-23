# GmToUnity

**GameMaker Studio 2(`.yyp` / `.yy` / `.gml`) 프로젝트를 Unity(C#) 프로젝트로 변환하는 하이브리드 AI 변환 데스크톱 툴**

정형 데이터(스프라이트, 오브젝트 메타데이터, 룸, 레이어, 타일셋, 사운드, 폰트, 패스, 애니메이션 커브, 시퀀스, 인스턴스 배치, 의존성 그래프)는 결정론적 파서로 처리하고, 비정형 로직(`.gml` 스크립트·이벤트·룸 생성 코드 및 GLSL ES `.vsh`/`.fsh` 셰이더)은 LLM으로 변환한 뒤 Roslyn 컴파일러 API 및 ShaderLab 구조 검증기로 정적 검증 및 자가 수정(Self-Healing)합니다. 최종 산출물은 `project_ir.json` + `Sprites/` + `Sounds/` + `Fonts/` + `Shaders/` + `Scripts/` + `Runtime/` + `Editor/` 단일 패키지로 내보내어 Unity 에디터 메뉴에서 한 번에 에셋·프리팹·씬으로 자동 생성할 수 있습니다.

---

## 주요 기술 스택 및 아키텍처

- **언어 / 런타임:** C# / `.NET 8.0`
- **데스크톱 GUI:** Avalonia UI `11.2.5` (MVVM 패턴, `CommunityToolkit.Mvvm`, 설정 영속화 `UserSettingsStore`)
- **GMS2 파싱:** `System.Text.Json` (`AllowTrailingCommas = true`, `JsonCommentHandling.Skip` — GMS 2.3~2023 `1.x` 및 GameMaker 2024+ `2.0` 동시 호환)
- **정적 검증:**
  - `Microsoft.CodeAnalysis.CSharp` (`4.11.0` Roslyn) + 내장 `UnityEngine` 2D 스텁(또는 로컬 Unity `Managed` DLL 경로 지정)
  - `ShaderStructureValidator`: Unity ShaderLab/HLSL(`.shader`) 기본 구조 검증(`Shader`, `SubShader`, `Pass`, `CGPROGRAM`/`HLSLPROGRAM`, `#pragma vertex`/`fragment`, 중괄호 균형) 및 폴백 `.shader` 스텁 생성
- **LLM 연동:** `ILlmTranspiler` 추상화 + 해시 기반 증분 변환 캐시(`FileTranspilationCache`)
  - Gemini REST API (`GeminiLlmTranspiler`, Structured Output JSON Schema 지원)
  - OpenAI 호환 로컬/클라우드 API (`OpenAiCompatibleLlmTranspiler` — Ollama, vLLM, LM Studio, OpenAI)
  - 드라이런 검증용 결정론적 `MockLlmTranspiler` (`--dry-run`)
- **Unity 에디터 브릿지:** `AssetDatabase`, `TextureImporter`, `AudioImporter`, `TrueTypeFontImporter`, `PrefabUtility`, `Tilemaps`, `AnimationClip`/`AnimatorController`, `EditorSceneManager` 기반 자동 임포터 (Unity 2022.3 LTS 및 Unity 6 공통 호환, 재임포트 충돌 병합 정책 지원)

---

## 솔루션 구조

```text
GmToUnity/
├── GmToUnity.sln
├── src/
│   ├── GmToUnity.Core/
│   │   ├── Exporting/           # UnityPackageExporter (원자적 스테이징 및 단일 출력 패키지 번들러)
│   │   ├── Models/Gms/          # .yyp, .yy (Sprite, Object, Room, Script, Sound, Tileset, Font, Path, Shader, AnimCurve, Sequence) 모델
│   │   ├── Models/IR/           # ProjectIr, 좌표계(Y-Down -> Y-Up) 및 PPU 변환기
│   │   ├── Parsing/             # GMS2 프로젝트 로더, 이벤트 매핑, 의존성 그래프 추출기
│   │   ├── Security/            # PathSafety (경로 탈출·심볼릭 링크 방지)
│   │   ├── Settings/            # UserSettingsStore (데스크톱 설정 원자적 저장/복원)
│   │   ├── Transpiling/         # 프롬프트 빌더, Structured Output 파서, LLM 클라이언트, ShaderStubGenerator, 변환 캐시, Self-Healing 파이프라인
│   │   └── Validation/          # Roslyn C# 정적 검증기, ShaderStructureValidator, UnityEngine 2D 스텁
│   ├── GmToUnity.Cli/           # 파싱·변환·패키지 내보내기 CLI 도구
│   └── GmToUnity.Desktop/       # Avalonia UI 데스크톱 앱 (트리뷰, 좌우 GML/C# 비교, 설정, 내보내기, 로그)
├── unity-bridge/
│   ├── Runtime/                 # Unity 2022.3 LTS / Unity 6 호환 GmBehaviour, GmRuntime, GmAudioLibrary, GmPathComponent, GmAnimCurveAsset
│   └── Editor/                  # Unity 자동 임포터 (GmToUnityImporter, GmToUnityIrModels)
├── samples/
│   └── SampleGms2Game/          # 파서·트랜스파일러·내보내기 검증용 샘플 GMS2 프로젝트
└── tests/
    └── GmToUnity.Core.Tests/    # xUnit 단위 테스트 (84개 테스트)
```

---

## 구현 현황

- [x] **Phase 1:** 솔루션 스캐폴딩, GMS2 `.yyp`/`.yy`/`.gml` 결정론적 파서, `ProjectIr`(Y-Down → Y-Up, PPU 기본값 `32`), CLI, Avalonia 기본 GUI
- [x] **Phase 2:** `GmBehaviour`/`GmRuntime` 런타임 어댑터(오디오, `ds_list`/`ds_map`, `view_camera`, 이동/거리, `DrawText`, `AnimCurveChannelEvaluate`), Roslyn 정적 검증기, Gemini/OpenAI-호환 LLM 트랜스파일러, Self-Healing 재시도 루프, 증분 변환 캐시, Room/Instance Creation Code 트랜스파일, Desktop 설정 영속화
- [x] **Phase 3:** `unity-bridge/Editor/` Unity 자동 임포터(스프라이트·다중 프레임 애니메이션·사운드·타일셋/타일맵·배경/에셋 레이어·패스·프리팹·씬·재임포트 병합 정책) 및 단일 출력 패키지 내보내기
- [x] **Phase 4 (확장 리소스 고도화):**
  - **Font:** `.ttf`/`.otf` 임포트(`TrueTypeFontImporter`) 및 TextMeshPro 설치 시 `TMP_FontAsset`(`_SDF.asset`) 자동 생성
  - **Shader:** `ILlmTranspiler` 파이프라인 GLSL ES(`.vsh`/`.fsh`) → Unity ShaderLab/HLSL(`.shader`) 변환, `ShaderStructureValidator` 구조 검증 및 폴백 `.shader` 스텁 내보내기
  - **AnimCurve:** `animcurves/*.yy` 파서/IR(Linear/Smooth/Bezier), `GmAnimCurveAsset`(`UnityEngine.AnimationCurve`) + `GmRuntime.AnimCurveChannelEvaluate` 런타임 API 및 `AnimCurves/*.asset` 자동 생성
  - **Sequence:** `sequences/*.yy` 파서/IR(Position/Scale/Rotation/Alpha 키프레임, PPU·Y-Up 변환, 그룹 트랙) 및 `Sequences/*.anim` + `AnimatorController` 자동 생성

---

## 시작하기

### 사전 요구 사항
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

### 빌드 및 테스트

```powershell
dotnet build GmToUnity.sln
dotnet test GmToUnity.sln
```

### 데스크톱 앱 실행

```powershell
dotnet run --project src/GmToUnity.Desktop -- samples/SampleGms2Game/SampleGms2Game.yyp
```

- 상단 **Export Unity Pkg...** 버튼으로 Unity 프로젝트의 `Assets/GmImported/<프로젝트명>` 폴더에 전체 번들을 한 번에 내보낼 수 있습니다.

### CLI 실행 예시

1. **GMS2 프로젝트 파싱 및 `project_ir.json` 추출:**

```powershell
dotnet run --project src/GmToUnity.Cli -- samples/SampleGms2Game/SampleGms2Game.yyp --out project_ir.json --ppu 32
```

2. **Gemini API로 GML/Shader 변환 후 Unity 출력 패키지 일괄 내보내기:**

```powershell
$env:GEMINI_API_KEY="YOUR_API_KEY"
dotnet run --project src/GmToUnity.Cli -- samples/SampleGms2Game/SampleGms2Game.yyp --transpile --provider gemini --model gemini-2.5-flash --export-unity out/GmImported
```

3. **로컬 Ollama(OpenAI 호환)로 변환 및 패키지 내보내기:**

```powershell
dotnet run --project src/GmToUnity.Cli -- samples/SampleGms2Game/SampleGms2Game.yyp --transpile --provider openai --endpoint http://localhost:11434/v1/chat/completions --model qwen2.5-coder:14b --export-unity out/GmImported
```

4. **변환 없이 구조/에셋/스텁만 Unity 패키지로 내보내기:**

```powershell
dotnet run --project src/GmToUnity.Cli -- samples/SampleGms2Game/SampleGms2Game.yyp --export-unity out/GmImported
```

---

## Unity 에디터에서 임포트하는 방법

1. 내보낸 출력 폴더(`project_ir.json`, `Sprites/`, `Sounds/`, `Fonts/`, `Shaders/`, `Scripts/`, `Runtime/`, `Editor/`)를 Unity 프로젝트의 `Assets/GmImported/` 하위에 복사하거나, 내보내기 시 해당 경로를 직접 지정합니다.
2. Unity 에디터에서 스크립트 컴파일이 완료될 때까지 기다립니다.
3. 상단 메뉴에서 **`Tools > GmToUnity > Import Bundled project_ir.json`**(또는 `Import From project_ir.json...`)을 실행하면:
   - **Sprites & Animations:** PPU, FilterMode(Point), Uncompressed, 커스텀 Pivot(`pivotX`, `pivotY`) 자동 설정 및 다중 프레임 스프라이트 `.anim`/`.controller` 생성
   - **Sounds & AudioLibrary:** 오디오 파일 임포트(`preloadAudioData`) 및 씬 내 `GmAudioLibrary` 자동 바인딩
   - **Fonts:** `.ttf`/`.otf` 임포트 및 TextMeshPro 설치 시 `TMP_FontAsset`(`_SDF.asset`) 자동 생성
   - **AnimCurves & Sequences:** `AnimCurves/*.asset`(`GmAnimCurveAsset`) 및 `Sequences/*.anim` + `.controller` 자동 생성
   - **Tilesets & Tilemaps:** 타일셋 스프라이트 슬라이싱, `Tile` 에셋 생성 및 `Grid`/`Tilemap` 배치
   - **Prefabs & Scenes:** `SpriteRenderer`, `BoxCollider2D`(GMS2 BBox·피벗 정렬), `Rigidbody2D`, `Animator`, 변환된 `GmBehaviour` 컴포넌트가 부착된 프리팹 및 룸 순서·Y-Up 좌표·배경/타일/에셋/패스·직교 카메라가 반영된 Unity 씬 생성 및 Build Settings 등록 (기존 프리팹/씬 존재 시 덮어쓰기/보존 선택 다이얼로그 제공)
