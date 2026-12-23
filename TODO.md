# GmToUnity TODO — 추후 작업 목록

Phase 1~3 핵심 파이프라인(GMS2 파서, LLM 트랜스파일러 + Roslyn 검증 루프, Avalonia GUI, Unity 자동 임포터 및 패키지 내보내기)이 구현된 이후, 실전 적용 및 고도화를 위해 진행할 작업 목록입니다.

---

## 1. 실환경 통합 검증 (E2E Verification)

- [ ] **Unity 에디터 실임포트 테스트 (Unity 2022.3 LTS / Unity 6)**
  - `GmToUnity.Cli --export-unity` 또는 Desktop `Export Unity Pkg...`로 생성한 번들을 실제 Unity 프로젝트의 `Assets/GmImported/`에 배치
  - `Tools > GmToUnity > Import Bundled project_ir.json` 실행 후 스프라이트 PPU/커스텀 피벗, `BoxCollider2D` 정렬, 프리팹 컴포넌트 부착, 씬 카메라/인스턴스 배치(`Y-Up`) 확인
- [ ] **실제 LLM 서버 연동 테스트**
  - Gemini API 키 연결 후 `SampleGms2Game` 및 실제 GMS2 프로젝트 대상 `--transpile` + Roslyn Self-Healing 성공률/재시도 횟수 측정
  - 로컬 Ollama(`qwen2.5-coder` 등) / vLLM / LM Studio 엔드포인트 연동 및 JSON 파싱·폴백 동작 검증
- [ ] **Avalonia 데스크톱 GUI 수동 UI/UX 점검**
  - `.yyp` 파일 선택, PPU 변경 후 리로드, Object 이벤트 전환, 우측 C# 직접 편집 + `Validate C#`, `Export Unity Pkg...` 폴더 선택 흐름 확인

---

## 2. GMS2 파서 & IR 확장 (미지원 리소스 대응)

현재 `OtherResources`(`ResourceStubIr`)로 메타데이터만 수집되는 리소스들을 본격 변환 대상으로 확장합니다.

- [x] **Room / Instance Creation Code 트랜스파일 연동** *(Phase 2 고도화 완료)*
  - `RoomIr.CreationCodeGml`, `RoomInstanceIr.CreationCodeGml`을 LLM 트랜스파일러(`TranspileRoomCreationCodeAsync`), `UnityBootstrapperClassName` 및 Unity 씬 부트스트래퍼에 연결 완료
- [x] **Sound (`sounds/*.yy`) 지원**
  - `GmsSound`/`SoundIr` 파싱, 오디오 파일(`.wav`, `.ogg`, `.mp3`, `.aiff`, `.flac`) 복사, `GmAudioLibrary` 및 `GmRuntime.AudioPlaySound(string, ...)` 매핑 완료
- [x] **TileSet & TileLayer (`tilesets/*.yy`, `GMRTileLayer`) Unity 씬 생성**
  - `GmsTileset`/`TilesetIr` 파싱, 타일셋 스프라이트 슬라이싱/`Tile` 에셋 생성, RLE·비압축 타일 데이터 디코딩 및 Unity `Grid` + `Tilemap` 자동 생성 완료
- [x] **Font (`fonts/*.yy`), Path (`paths/*.yy`), Shader (`shaders/*.yy`) 변환 지원**
  - Font/Path/Shader 파서·IR·내보내기(`Fonts/`, `Shaders/`) 및 `GmPathComponent` 씬 배치 지원 (Sequence는 추후 단계)

---

## 3. LLM 트랜스파일러 & Roslyn 검증 고도화

- [x] **`GmBehaviour` / `GmRuntime` GML API 커버리지 확장**
  - `audio_play_sound`(`AudioPlaySound`), `instance_nearest`(`InstanceNearest`), `distance_to_object`/`distance_to_point`(`DistanceToObject`/`DistanceToPoint`), `move_towards_point`/`motion_set`/`motion_add`(`MoveTowardsPoint`/`MotionSet`/`MotionAdd`), `draw_text`/`draw_set_color`/`draw_set_alpha`(`DrawText`/`DrawSetColor`/`DrawSetAlpha`), `ds_list_*`/`ds_map_*`(`DsList*`/`DsMap*`), `view_camera`/`camera_get_view_*`/`camera_set_view_*`(`ViewCamera`/`CameraGetView*`/`CameraSetView*`) 구현 및 `GmlPromptBuilder` 동기화 완료
- [x] **변환 캐싱 및 증분 변환**
  - 이미 Roslyn 검증을 통과한 스크립트/오브젝트/룸 생성 코드는 `.gml` 해시가 바뀌지 않았으면 재변환을 건너뛰도록 캐시(`FileTranspilationCache`) 지원 완료
- [x] **Desktop 설정 영속화**
  - 마지막으로 연 `.yyp` 경로, Provider, Endpoint, Model, PPU, MaxRepairAttempts, Unity Managed DLL 경로를 `UserSettingsStore`(`desktop_settings.json`)에 원자적으로 저장/복원 (API 키 제외)
- [x] **로컬 Unity `Managed` DLL 연동 테스트**
  - `UnityManagedDllIntegrationTests`로 `RoslynValidatorOptions.UnityManagedDllDirectory` 디스크 DLL 로드 및 폴백 동작 검증 완료

---

## 4. Unity 에디터 브릿지 (`unity-bridge/Editor/`) 고도화

- [x] **다중 프레임 스프라이트 애니메이션 자동 생성**
  - 프레임이 2장 이상인 스프라이트(`SpriteIr.Frames`)에 대해 `.anim` (`AnimationClip`) 및 `AnimatorController` 자동 생성 후 프리팹 `Animator`에 연결 완료
- [x] **배경/타일/에셋 레이어 및 오디오/패스 Unity 씬 배치**
  - `GMRBackgroundLayer`, `GMRTileLayer`(`Grid`+`Tilemap`), `GMRAssetLayer`, `AudioListener`+`GmAudioLibrary`, `GmPathComponent` 자동 배치 완료
- [x] **재임포트 병합 정책**
  - `GmToUnityImporter`에 `GmReimportPolicy`(`Overwrite` / `PreserveExisting`) 및 기존 프리팹/씬 충돌 감지 다이얼로그(`DisplayDialogComplex`) 구현 완료

---

## 5. 빌드·배포 자동화 (CI/CD)

- [ ] **GitHub Actions 워크플로우 추가**
  - Push/PR마다 `dotnet build` 및 `dotnet test` 자동 실행
- [ ] **배포용 패키징 스크립트**
  - Windows/macOS/Linux용 `dotnet publish` (Self-Contained / Single-File) 빌드 및 릴리스 아티팩트 생성
