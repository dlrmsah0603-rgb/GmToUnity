# GmToUnity

**GameMaker Studio 2(`.yyp` / `.yy` / `.gml`) 프로젝트를 Unity(C#) 프로젝트로 변환하는 하이브리드 AI 변환 데스크톱 툴**

정형 데이터(스프라이트, 오브젝트 메타데이터, 룸, 레이어, 인스턴스 배치, 의존성 그래프)는 결정론적 파서로 처리하고, 비정형 로직(`.gml` 스크립트·이벤트)은 LLM으로 C# 변환한 뒤 Roslyn 컴파일러 API로 구문·타입 오류를 정적 검증 및 자가 수정(Self-Healing)합니다. 최종 산출물은 `project_ir.json` + `Sprites/` + `Scripts/` + `Runtime/` + `Editor/` 단일 패키지로 내보내어 Unity 에디터 메뉴에서 한 번에 에셋·프리팹·씬으로 자동 생성할 수 있습니다.

---

## 주요 기술 스택 및 아키텍처

- **언어 / 런타임:** C# / `.NET 8.0`
- **데스크톱 GUI:** Avalonia UI `11.2.5` (MVVM 패턴, `CommunityToolkit.Mvvm`)
- **GMS2 파싱:** `System.Text.Json` (`AllowTrailingCommas = true`, `JsonCommentHandling.Skip` — GMS 2.3~2023 `1.x` 및 GameMaker 2024+ `2.0` 동시 호환)
- **정적 검증:** `Microsoft.CodeAnalysis.CSharp` (`4.11.0` Roslyn) + 내장 `UnityEngine` 2D 스텁(또는 로컬 Unity `Managed` DLL 경로 지정)
- **LLM 연동:** `ILlmTranspiler` 추상화
  - Gemini REST API (`GeminiLlmTranspiler`, Structured Output JSON Schema 지원)
  - OpenAI 호환 로컬/클라우드 API (`OpenAiCompatibleLlmTranspiler` — Ollama, vLLM, LM Studio, OpenAI)
- **Unity 에디터 브릿지:** `AssetDatabase`, `TextureImporter`, `PrefabUtility`, `EditorSceneManager` 기반 자동 임포터 (Unity 2022.3 LTS 및 Unity 6 공통 호환)

---

## 솔루션 구조

```text
GamemanagerToUnity_tool/
├── GmToUnity.sln
├── src/
│   ├── GmToUnity.Core/
│   │   ├── Exporting/           # UnityPackageExporter (단일 출력 패키지 번들러)
│   │   ├── Models/Gms/          # .yyp, .yy (Sprite, Object, Room, Script) 역직렬화 모델
│   │   ├── Models/IR/           # ProjectIr, 좌표계(Y-Down -> Y-Up) 및 PPU 변환기
│   │   ├── Parsing/             # GMS2 프로젝트 로더, 이벤트 매핑, 의존성 그래프 추출기
│   │   ├── Transpiling/         # 프롬프트 빌더, Structured Output 파서, LLM 클라이언트, Self-Healing 파이프라인
│   │   └── Validation/          # Roslyn C# 정적 검증기 및 UnityEngine 2D 스텁
│   ├── GmToUnity.Cli/           # 파싱·변환·패키지 내보내기 CLI 도구
│   └── GmToUnity.Desktop/       # Avalonia UI 데스크톱 앱 (트리뷰, 좌우 GML/C# 비교, 설정, 내보내기, 로그)
├── unity-bridge/
│   ├── Runtime/                 # Unity 2022.3 LTS / Unity 6 호환 GmBehaviour, GmRuntime 어댑터
│   └── Editor/                  # Unity 자동 임포터 (GmToUnityImporter, GmToUnityIrModels)
├── samples/
│   └── SampleGms2Game/          # 파서·트랜스파일러·내보내기 검증용 샘플 GMS2 프로젝트
└── tests/
    └── GmToUnity.Core.Tests/    # xUnit 단위 테스트 (30개 테스트)
```

---

## 구현 현황

- [x] **Phase 1:** 솔루션 스캐폴딩, GMS2 `.yyp`/`.yy`/`.gml` 결정론적 파서, `ProjectIr`(Y-Down → Y-Up, PPU 기본값 `32`), CLI, Avalonia 기본 GUI
- [x] **Phase 2:** `GmBehaviour`/`GmRuntime` 런타임 어댑터, Roslyn 정적 검증기, Gemini/OpenAI-호환 LLM 트랜스파일러, Self-Healing 재시도 루프, Desktop 좌우 GML/C# 비교 뷰어 및 LLM 설정 UI
- [x] **Phase 3:** `unity-bridge/Editor/` Unity 자동 임포터(`AssetDatabase`, `TextureImporter`, `PrefabUtility`, `EditorSceneManager`) 및 `project_ir.json` + `Sprites/` + `Scripts/` + `Runtime/` + `Editor/` 단일 출력 패키지 내보내기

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

2. **Gemini API로 GML → C# 변환 후 Unity 출력 패키지 일괄 내보내기:**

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

1. 내보낸 출력 폴더(`project_ir.json`, `Sprites/`, `Scripts/`, `Runtime/`, `Editor/`)를 Unity 프로젝트의 `Assets/GmImported/` 하위에 복사하거나, 내보내기 시 해당 경로를 직접 지정합니다.
2. Unity 에디터에서 스크립트 컴파일이 완료될 때까지 기다립니다.
3. 상단 메뉴에서 **`Tools > GmToUnity > Import Bundled project_ir.json`**(또는 `Import From project_ir.json...`)을 실행하면:
   - **Sprites:** PPU, FilterMode(Point), Uncompressed, 커스텀 Pivot(`pivotX`, `pivotY`) 자동 설정
   - **Prefabs:** `SpriteRenderer`, `BoxCollider2D`(GMS2 BBox·피벗 정렬), `Rigidbody2D`, 변환된 `GmBehaviour` 컴포넌트가 부착된 프리팹 자동 생성
   - **Scenes:** 룸 순서(`orderIndex`), Y-Up 좌표, `sortingOrder`, 인스턴스 스케일/회전/틴트 컬러 및 직교 카메라가 반영된 Unity 씬 생성 및 Build Settings 등록
