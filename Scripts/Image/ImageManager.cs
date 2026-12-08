using UnityEngine;
using UnityEngine.UI;
using System.Collections;

/// <summary>
/// 이미지 로딩 및 표시를 관리하는 매니저
/// 로컬(Resources) 또는 AssetBundle 이미지 로드 지원
/// </summary>
public class ImageManager : MonoBehaviour
{
    [Header("이미지 참조")]
    [SerializeField] private Image originalImage;
    [SerializeField] private Image differenceImage;
    
    [Header("로컬 이미지 설정")]
    private string originalImageName = "origin";
    private string differenceImageName = "diff";

    [Header("AssetBundle 설정")]
    [SerializeField] private StageAssetBundleManager stageBundleManager;

    void Start()
    {
        // 초기화 (필요시 추가)
    }

    /// <summary>
    /// 테마, 스테이지와 문제 번호로 이미지 로드
    /// 에디터: Resources 먼저 시도, 실패 시 AssetBundle 폴백
    /// WebGL: AssetBundle만 시도
    /// </summary>
    public void LoadQuestion(int themeNumber, int stageNumber, int questionNumber)
    {
        StartCoroutine(LoadQuestionWithFallback(themeNumber, stageNumber, questionNumber));
    }

    /// <summary>
    /// 스테이지와 문제 번호로 이미지 로드 (기존 호환성 유지)
    /// </summary>
    public void LoadQuestion(int stageNumber, int questionNumber)
    {
        // 테마 정보가 없으면 기본 테마(1)로 로드
        LoadQuestion(1, stageNumber, questionNumber);
    }

    /// <summary>
    /// 로컬 이미지 로드 (Resources) - 테마별 경로 (코루틴 버전, 성공 여부 반환)
    /// </summary>
    private IEnumerator LoadQuestionLocalWithCheck(int themeNumber, int stageNumber, int questionNumber, System.Action<bool> onComplete = null)
    {
        // 로딩 카운터 초기화
        loadingImageCount = 0;
        loadedImageCount = 0;
        bool originSuccess = false;
        bool diffSuccess = false;
        
        string path = $"Stages/Theme{themeNumber}/Stage{stageNumber}/Question{questionNumber}";
        
        // 원본 이미지 로드
        yield return StartCoroutine(LoadImageLocalAsync(originalImage, $"{path}/{originalImageName}", (success) =>
        {
            originSuccess = success;
        }));
        
        // 차이 이미지 로드
        yield return StartCoroutine(LoadImageLocalAsync(differenceImage, $"{path}/{differenceImageName}", (success) =>
        {
            diffSuccess = success;
        }));
        
        // 두 이미지 모두 성공했는지 확인
        bool allSuccess = originSuccess && diffSuccess;
        onComplete?.Invoke(allSuccess);
        
        if (allSuccess)
        {
            // 모든 이미지 로드 완료 이벤트 호출
            OnAllImagesLoaded?.Invoke();
        }
        else
        {
            Debug.LogWarning($"[ImageManager] Resources에서 이미지 로드 실패: Theme{themeNumber}/Stage{stageNumber}/Question{questionNumber}");
        }
    }


    private int loadingImageCount = 0; // 로딩 중인 이미지 개수
    private int loadedImageCount = 0; // 로드 완료된 이미지 개수
    public System.Action OnAllImagesLoaded; // 모든 이미지 로드 완료 이벤트

    /// <summary>
    /// 로컬 이미지 비동기 로드 코루틴 (성공 여부 콜백 포함)
    /// </summary>
    private IEnumerator LoadImageLocalAsync(Image imageComponent, string imagePath, System.Action<bool> onComplete = null)
    {
        if (imageComponent == null)
        {
            Debug.LogError("Image 컴포넌트가 할당되지 않았습니다!");
            onComplete?.Invoke(false);
            yield break;
        }
        
        // 비동기 로딩
        ResourceRequest request = Resources.LoadAsync<Sprite>(imagePath);
        
        // 로드 완료까지 대기 (프레임 분산)
        while (!request.isDone)
        {
            yield return null; // 매 프레임 체크하여 프레임 드롭 방지
        }
        
        Sprite sprite = request.asset as Sprite;
        bool success = false;
        
        if (sprite != null)
        {
            imageComponent.sprite = sprite;
            imageComponent.preserveAspect = false;
            imageComponent.type = Image.Type.Simple;
            success = true;
        }
        else
        {
            Debug.LogWarning($"[ImageManager] Resources 이미지를 찾을 수 없습니다: {imagePath}");
        }
        
        onComplete?.Invoke(success);
    }

    /// <summary>
    /// 이미지 컴포넌트 반환 (차이점 감지용)
    /// </summary>
    public Image GetOriginalImage()
    {
        return originalImage;
    }

    public Image GetDifferenceImage()
    {
        return differenceImage;
    }
    
    /// <summary>
    /// 이미지 로드 (에디터: AssetBundle 우선, 실패 시 Resources 폴백 / WebGL: AssetBundle만)
    /// </summary>
    private IEnumerator LoadQuestionWithFallback(int themeNumber, int stageNumber, int questionNumber)
    {
        #if UNITY_WEBGL && !UNITY_EDITOR
        // WebGL에서는 AssetBundle만 시도 (Local 폴백 없음)
        yield return StartCoroutine(LoadQuestionFromAssetBundle(themeNumber, stageNumber, questionNumber, null));
        #else
        // 에디터/기타 플랫폼: AssetBundle 우선 시도, 실패 시 Resources 폴백
        bool bundleSuccess = false;
        yield return StartCoroutine(LoadQuestionFromAssetBundle(themeNumber, stageNumber, questionNumber, (success) =>
        {
            bundleSuccess = success;
        }));
        
        // AssetBundle 로드 실패 시 Resources로 폴백
        if (!bundleSuccess)
        {
            Debug.LogWarning($"[ImageManager] AssetBundle 로드 실패, Resources로 폴백: Theme{themeNumber}/Stage{stageNumber}/Question{questionNumber}");
            yield return StartCoroutine(LoadQuestionLocalWithCheck(themeNumber, stageNumber, questionNumber, null));
        }
        #endif
    }
    
    /// <summary>
    /// AssetBundle에서 이미지 로드
    /// </summary>
    private IEnumerator LoadQuestionFromAssetBundle(int themeNumber, int stageNumber, int questionNumber, System.Action<bool> onComplete = null)
    {
        loadingImageCount = 0;
        loadedImageCount = 0;
        
        if (stageBundleManager == null)
        {
            stageBundleManager = StageAssetBundleManager.Instance;
            if (stageBundleManager == null)
            {
                Debug.LogError("[ImageManager] StageAssetBundleManager를 찾을 수 없습니다!");
                yield break;
            }
        }
        
        // 스테이지 번들 로드
        bool bundleLoaded = false;
        yield return stageBundleManager.LoadStageBundle(themeNumber, stageNumber, (success) =>
        {
            bundleLoaded = success;
        });
        
        if (!bundleLoaded)
        {
            Debug.LogError($"[ImageManager] 스테이지 번들 로드 실패: stage{stageNumber}");
            onComplete?.Invoke(false);
            yield break;
        }
        
        // AssetBundle에서 이미지 로드
        loadingImageCount = 2;
        
        // 원본 이미지
        Sprite originSprite = stageBundleManager.LoadSpriteFromBundle(themeNumber, stageNumber, questionNumber, true);
        bool originLoaded = false;
        if (originSprite != null && originalImage != null)
        {
            originalImage.sprite = originSprite;
            originalImage.preserveAspect = false;
            originalImage.type = Image.Type.Simple;
            originLoaded = true;
        }
        else
        {
            Debug.LogWarning($"[ImageManager] AssetBundle에서 원본 이미지 로드 실패: Stage{stageNumber}/Question{questionNumber}");
        }
        loadedImageCount++;
        
        // 차이 이미지
        Sprite diffSprite = stageBundleManager.LoadSpriteFromBundle(themeNumber, stageNumber, questionNumber, false);
        bool diffLoaded = false;
        if (diffSprite != null && differenceImage != null)
        {
            differenceImage.sprite = diffSprite;
            differenceImage.preserveAspect = false;
            differenceImage.type = Image.Type.Simple;
            diffLoaded = true;
        }
        else
        {
            Debug.LogWarning($"[ImageManager] AssetBundle에서 차이 이미지 로드 실패: Stage{stageNumber}/Question{questionNumber}");
        }
        loadedImageCount++;
        
        // 로드 성공 여부 확인
        bool success = originLoaded && diffLoaded;
        onComplete?.Invoke(success);
        
        // 모든 이미지 로드 완료
        if (loadedImageCount >= loadingImageCount)
        {
            OnAllImagesLoaded?.Invoke();
            loadingImageCount = 0;
            loadedImageCount = 0;
        }
    }
}
