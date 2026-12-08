using UnityEngine;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// 이미지 프리로더 - 스테이지 시작 시 모든 문제 이미지를 미리 로드
/// </summary>
public class ImagePreloader : MonoBehaviour
{
    // 스테이지당 문제 수 (요구사항: 3 -> 1)
    private const int QUESTIONS_PER_STAGE = 1;

    [Header("참조")]
    [SerializeField] private ImageManager imageManager;

    [Header("프리로드 설정")]
    [SerializeField] private int questionsPerStage = QUESTIONS_PER_STAGE; // 스테이지당 문제 개수

    private Dictionary<string, Sprite> preloadedImages = new Dictionary<string, Sprite>(); // 프리로드된 이미지 캐시
    private bool isPreloading = false;
    private int currentPreloadingStage = 0;

    public System.Action<int, int> OnPreloadProgress; // (로드된 개수, 전체 개수)
    public System.Action OnPreloadComplete; // 프리로드 완료

    private void Awake()
    {
        // 인스펙터에 기존 값(예: 3)이 직렬화돼 있어도 런타임 동작은 1문제로 고정
        questionsPerStage = QUESTIONS_PER_STAGE;
    }

    /// <summary>
    /// 스테이지의 모든 문제 이미지 프리로드 (테마별 경로)
    /// </summary>
    public void PreloadStageImages(int themeNumber, int stageNumber, System.Action onComplete = null)
    {
        if (isPreloading)
        {
            Debug.LogWarning("이미 프리로드 중입니다!");
            return;
        }

        StartCoroutine(PreloadStageImagesCoroutine(themeNumber, stageNumber, onComplete));
    }

    /// <summary>
    /// 스테이지의 모든 문제 이미지 프리로드 (기존 호환성 유지)
    /// </summary>
    public void PreloadStageImages(int stageNumber, System.Action onComplete = null)
    {
        // 테마 정보가 없으면 기본 테마(1)로 프리로드
        PreloadStageImages(1, stageNumber, onComplete);
    }

    /// <summary>
    /// 스테이지 이미지 프리로드 코루틴
    /// </summary>
    private IEnumerator PreloadStageImagesCoroutine(int themeNumber, int stageNumber, System.Action onComplete)
    {
        isPreloading = true;
        currentPreloadingStage = stageNumber;
        
        // 이전 스테이지 이미지 캐시 클리어 (메모리 절약)
        if (currentPreloadingStage != stageNumber)
        {
            ClearPreloadedImages();
        }

        int loadedCount = 0;
        int totalCount = questionsPerStage * 2; // 문제당 원본 + 차이 이미지 = 2개

        // 각 문제의 이미지를 순차적으로 로드
        for (int questionNum = 1; questionNum <= questionsPerStage; questionNum++)
        {
            // 원본 이미지 로드
            yield return StartCoroutine(PreloadImage(themeNumber, stageNumber, questionNum, true));
            loadedCount++;
            OnPreloadProgress?.Invoke(loadedCount, totalCount);

            // 차이 이미지 로드
            yield return StartCoroutine(PreloadImage(themeNumber, stageNumber, questionNum, false));
            loadedCount++;
            OnPreloadProgress?.Invoke(loadedCount, totalCount);
        }

        isPreloading = false;
        OnPreloadComplete?.Invoke();
        onComplete?.Invoke();
    }

    /// <summary>
    /// 단일 이미지 프리로드 (테마별 경로)
    /// </summary>
    private IEnumerator PreloadImage(int themeNumber, int stageNumber, int questionNumber, bool isOriginal)
    {
        string cacheKey = GetCacheKey(themeNumber, stageNumber, questionNumber, isOriginal);

        // 이미 캐시에 있으면 스킵
        if (preloadedImages.ContainsKey(cacheKey))
        {
            yield break;
        }

        if (imageManager != null)
        {
            // 로컬 모드: Resources에서 비동기 로드 (테마별 경로)
            string imagePath = $"Stages/Theme{themeNumber}/Stage{stageNumber}/Question{questionNumber}/{(isOriginal ? "origin" : "diff")}";
            
            // 비동기 로딩으로 변경
            ResourceRequest request = Resources.LoadAsync<Sprite>(imagePath);
            
            // 프레임 분산을 위해 로드 완료까지 대기
            while (!request.isDone)
            {
                yield return null; // 매 프레임 체크하여 프레임 드롭 방지
            }
            
            Sprite sprite = request.asset as Sprite;
            if (sprite != null)
            {
                preloadedImages[cacheKey] = sprite;
            }
            else
            {
                //Debug.LogWarning($"이미지를 찾을 수 없습니다: {imagePath}");
            }
        }
    }

    /// <summary>
    /// 캐시 키 생성
    /// </summary>
    private string GetCacheKey(int themeNumber, int stageNumber, int questionNumber, bool isOriginal)
    {
        return $"T{themeNumber}_S{stageNumber}_Q{questionNumber}_{(isOriginal ? "O" : "D")}";
    }

    /// <summary>
    /// 프리로드된 이미지 가져오기 (테마별 경로)
    /// </summary>
    public Sprite GetPreloadedImage(int themeNumber, int stageNumber, int questionNumber, bool isOriginal)
    {
        string cacheKey = GetCacheKey(themeNumber, stageNumber, questionNumber, isOriginal);
        if (preloadedImages.ContainsKey(cacheKey))
        {
            return preloadedImages[cacheKey];
        }
        return null;
    }

    /// <summary>
    /// 프리로드된 이미지 캐시 클리어
    /// </summary>
    public void ClearPreloadedImages()
    {
        preloadedImages.Clear();
        Resources.UnloadUnusedAssets(); // 사용하지 않는 리소스 해제
        System.GC.Collect(); // 가비지 컬렉션
    }

    /// <summary>
    /// 프리로드 중인지 확인
    /// </summary>
    public bool IsPreloading()
    {
        return isPreloading;
    }
}

