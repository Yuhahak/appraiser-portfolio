# 기억마을 감정사 (Appraiser) — 핵심 코드 발췌

모바일 세로형 다른 그림 찾기 게임의 Unity 클라이언트 코드 중, 설계 의도를 보여주는 핵심 부분만 골라 정리한 저장소입니다.
직접 작성한 전체 스크립트(64개, 약 2만 5천 줄) 중 21개 파일, 약 6,300줄을 발췌했으며, 발췌 코드만으로는 빌드되지 않습니다.

| 항목 | 내용 |
|---|---|
| 엔진 | Unity 6 (6000.0.63f1) |
| 플랫폼 | Apps in Toss (WebGL), 모바일 세로 화면 |
| 기간 | (입력) |
| 역할 | Unity 클라이언트 개발 |
| 외부 라이브러리 | DOTween (마커·힌트 연출) |

## 스크립트 허브

파일 이름을 누르면 해당 스크립트로 이동합니다.

### GameLogic — 터치 판정과 정답·오답 처리
- [`DifferenceDetector.cs`](Scripts/GameLogic/DifferenceDetector.cs)

### Image — 이미지 로드·프리로드·차이점 탐지
- [`ImageComparer.cs`](Scripts/Image/ImageComparer.cs)
- [`ImageManager.cs`](Scripts/Image/ImageManager.cs)
- [`ImagePreloader.cs`](Scripts/Image/ImagePreloader.cs)

### AssetBundle — 스테이지별 CDN 다운로드와 IndexedDB 캐시
- [`StageAssetBundleManager.cs`](Scripts/AssetBundle/StageAssetBundleManager.cs)
- [`AssetBundleCDNLoader.cs`](Scripts/AssetBundle/AssetBundleCDNLoader.cs)
- [`AssetBundleConfig.cs`](Scripts/AssetBundle/AssetBundleConfig.cs)
- [`AssetBundleLoader.jslib`](Scripts/AssetBundle/AssetBundleLoader.jslib)

### Data — 문제·진행 데이터와 로더
- [`QuestionData.cs`](Scripts/Data/QuestionData.cs)
- [`QuestionDataLoader.cs`](Scripts/Data/QuestionDataLoader.cs)
- [`ProgressData.cs`](Scripts/Data/ProgressData.cs)

### Core — 타이머·시작 메모리·성능 측정
- [`TimerManager.cs`](Scripts/Core/TimerManager.cs)
- [`MemoryPreoptimizer.cs`](Scripts/Core/MemoryPreoptimizer.cs)
- [`StartupProfiler.cs`](Scripts/Core/StartupProfiler.cs)

### UI — Safe Area·화면 비율 대응
- [`SafeArea.cs`](Scripts/UI/SafeArea.cs)
- [`SafeAreaInsets.jslib`](Scripts/UI/SafeAreaInsets.jslib)
- [`AdaptiveCanvasScaler.cs`](Scripts/UI/AdaptiveCanvasScaler.cs)

### Editor — 차이점 자동 생성·번들 빌드·WebGL 최적화
- [`AutoDifferenceFinder.cs`](Scripts/Editor/AutoDifferenceFinder.cs)
- [`BatchImageComparer.cs`](Scripts/Editor/BatchImageComparer.cs)
- [`StageImageBundleBuilder.cs`](Scripts/Editor/StageImageBundleBuilder.cs)
- [`WebGLSpriteOptimizer.cs`](Scripts/Editor/WebGLSpriteOptimizer.cs)

## 터치 판정 ([`DifferenceDetector`](Scripts/GameLogic/DifferenceDetector.cs))

```
터치 스크린 좌표
   │  RectTransformUtility.RectangleContainsScreenPoint
   ▼
원본/차이 이미지 중 터치된 쪽 판별
   │  ScreenPointToLocalPointInRectangle
   ▼
이미지 로컬 좌표 → 정규화 좌표 (0~1)
   │  문제 JSON의 차이점 좌표와 거리 비교 (반경 0.1)
   ▼
이미 찾음 → 무시 │ 새로 찾음 → 양쪽 이미지에 마커 │ 오답 → 파티클 + OnWrongClick
```

- **해상도 독립 좌표**: 차이점 위치를 픽셀이 아니라 0~1 정규화 좌표로 저장해, 화면 크기나 이미지 표시 크기가 달라도 같은 데이터를 씁니다.
- **중복 판정 방지**: 찾은 차이점을 플래그 배열로 관리하고, 이미 찾은 영역을 다시 누르면 오답 처리 없이 무시합니다.
- **표시 좌표 역변환**: 정답 위치를 정규화 좌표 → 로컬 → 스크린 순서로 되돌려 원본·차이 이미지 양쪽에 같은 위치의 마커를 표시합니다.

## 차이점 자동 탐지 ([`ImageComparer`](Scripts/Image/ImageComparer.cs))

문제를 만들 때 차이점 좌표를 손으로 찍지 않도록, 원본·차이 이미지 쌍에서 좌표를 자동으로 뽑는 알고리즘입니다.

1. 이미지를 블록(기본 30px) 단위로 나누고 블록별 평균 색을 비교합니다.
2. 차이가 임계값을 넘어도, 주변 8칸 중 차이가 있는 블록이 없으면 노이즈로 보고 제외합니다.
3. 연결된 차이 블록을 그룹으로 묶고, 최소 블록 수 미만인 그룹은 버립니다.
4. 그룹 중심을 정규화 좌표로 바꿔 문제 JSON에 저장합니다.

에디터 툴 [`AutoDifferenceFinder`](Scripts/Editor/AutoDifferenceFinder.cs)(한 쌍 미리보기·수동 보정), [`BatchImageComparer`](Scripts/Editor/BatchImageComparer.cs)(폴더 일괄 처리)가 이 알고리즘을 사용합니다.

## 에셋번들 CDN 로딩

초기 빌드에 모든 스테이지 이미지를 넣으면 빌드 용량과 로딩 시간이 함께 늘어나, 스테이지별 에셋번들로 분리해 필요할 때 받도록 바꿨습니다.

```
StageAssetBundleManager.LoadStageBundle(theme, stage)
   │  번들 이름: theme{n}_stage{m}
   ▼
AssetBundleCDNLoader (요청 ID로 콜백 구분)
   ├─ WebGL   : .jslib → fetch(CDN) → IndexedDB → 정확한 크기 `_malloc` 후 WASM 힙 복사
   └─ 에디터  : UnityWebRequest / StreamingAssets 폴백
   ▼
번들 헤더 검증 (CDN 오류 HTML 페이지가 번들로 로드되는 것 방지)
   ▼
AssetBundle.LoadFromMemory(Async) / LoadFromFileAsync → 스프라이트·문제 JSON 로드
```

핵심 파일: [`StageAssetBundleManager.cs`](Scripts/AssetBundle/StageAssetBundleManager.cs), [`AssetBundleCDNLoader.cs`](Scripts/AssetBundle/AssetBundleCDNLoader.cs), [`AssetBundleLoader.jslib`](Scripts/AssetBundle/AssetBundleLoader.jslib)

- **브라우저 영구 캐시**: WebGL에서는 받은 번들을 IndexedDB에 저장해, 다시 실행할 때 네트워크 없이 불러옵니다.
- **정확한 크기 할당**: IndexedDB에서 읽은 바이트 수만큼만 `_malloc`하고, C#에서 복사 후 `BundleFree`로 해제합니다.
- **버전 기반 캐시 무효화**: 앱 버전이 바뀌면 메모리 번들과 IndexedDB 캐시를 모두 비웁니다.
- **HTTPS 강제**: `http://` 주소는 다운로드 전에 거부합니다.
- **공통 로드 경로**: 스테이지 번들과 테마 목록 번들은 `CoLoadThemeBundle` 한 흐름을 공유합니다.
- **번들 단위 언로드**: 현재 테마를 제외한 스테이지 목록 번들을 내려 메모리를 회수합니다.

## WebGL·모바일 대응

| 파일 | 역할 |
|---|---|
| [`MemoryPreoptimizer`](Scripts/Core/MemoryPreoptimizer.cs) | 씬 로드 전에 텍스처 스트리밍 예산(128MB)과 오디오 샘플레이트(22,050Hz)를 WebGL 기준으로 설정 |
| [`StartupProfiler`](Scripts/Core/StartupProfiler.cs) | 시작 단계별 경과 시간을 기록해 초기 로딩 병목을 측정 |
| [`ImagePreloader`](Scripts/Image/ImagePreloader.cs) | 스테이지 시작 시 문제 이미지를 미리 로드해 문제 전환 시 대기를 없앰 |
| [`TimerManager`](Scripts/Core/TimerManager.cs) | 제한 시간 UI를 매 프레임이 아니라 0.1초 간격으로 갱신 |
| [`SafeArea`](Scripts/UI/SafeArea.cs) + [`SafeAreaInsets.jslib`](Scripts/UI/SafeAreaInsets.jslib) | Apps in Toss가 전달하는 노치·홈 인디케이터 영역을 받아 UI에 반영 |
| [`AdaptiveCanvasScaler`](Scripts/UI/AdaptiveCanvasScaler.cs) | 화면 비율(일반 세로·좁은 세로·태블릿 세로)에 따라 Canvas 맞춤 기준을 자동 조정 |
| [`WebGLSpriteOptimizer`](Scripts/Editor/WebGLSpriteOptimizer.cs) | 스프라이트를 ASTC 8×8, 최대 512px(배경 1024px)로 일괄 설정 |

## 알려진 한계와 개선 계획

발췌하지 않은 부분까지 포함한 전체 프로젝트 기준입니다.

- **거대 클래스**: `LobbyManager`(약 2,700줄), `GameManager`·`ProgressManager`(각 약 1,100~1,200줄)가 UI·진행·네트워크를 함께 다룹니다. 발췌본의 `DifferenceDetector`도 UI·힌트·판정을 한 클래스에 두고 있어 분리 여지가 있습니다.
- **경로 마커 의존**: StreamingAssets 버전 경로는 인스펙터의 product 폴더명(`streamingAssetsProductFolder`)으로 찾습니다. 배포 폴더 이름이 바뀌면 이 값도 맞춰야 합니다.
- **JS ↔ C# 복사**: WebGL 로드 시 IndexedDB → WASM 힙 → `byte[]`로 한 번 더 복사됩니다. 큰 번들에서는 비용이 남을 수 있습니다.
