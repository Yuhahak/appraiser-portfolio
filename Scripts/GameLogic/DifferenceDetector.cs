using DG.Tweening;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 차이점 감지 및 클릭 처리를 담당하는 매니저
/// </summary>
public class DifferenceDetector : MonoBehaviour
{
    [Header("참조")]
    [SerializeField] private ImageManager imageManager;

    [Header("차이점 설정")]
    [SerializeField] private float defaultDetectionRadius = 75f; // 기본 감지 반경 (픽셀)
    [SerializeField] private GameObject markerPrefab; // 차이점 마커 프리팹
    [SerializeField] private Transform markerParent; // 마커 부모 오브젝트
    
    private const float FIXED_DETECTION_RADIUS = 0.1f; // 고정 감지 반경 (정규화된 값) - 클릭 판정 범위


    [Header("파티클")]
    [SerializeField] private ParticleSystem particle_Correct; // 정답 클릭 파티클
    [SerializeField] private ParticleSystem particle_Wrong; // 정답 클릭 파티클

    [Header("힌트")]
    [SerializeField] private RectTransform img_HintStar; // 힌트 별 이미지
    private RectTransform img_HintStar_Original; // 원본 이미지로 날아갈 힌트 별 (런타임 생성)
    private bool hintAnimationInProgress = false;

    [Header("UI")]
    [SerializeField] private RectTransform rect_GUI_Center;

    [Header("테스트용 차이점 위치 (임시, JSON 없을 때 사용)")]
    private Vector2 testDifferencePosition = new Vector2(0, 0);
    [SerializeField] private bool useTestPosition = true; // 테스트 위치 사용 여부

    private bool isDetectionEnabled = false;
    private bool isPaused = false; // 일시정지 상태
    private int foundDifferences = 0;
    private int totalDifferences = 1;
    private QuestionData currentQuestionData; // 현재 문제 데이터
    private bool[] foundDifferenceFlags; // 이미 찾은 차이점 체크
    private List<GameObject> temporaryMarkers = new List<GameObject>(); // 임시 마커 (3초 후 제거용)
    private Vector2 lastClickScreenPosition; // 마지막 클릭한 스크린 좌표

    public System.Action OnAllDifferencesFound;
    public System.Action OnWrongClick; // 틀린 클릭 이벤트

    void Update()
    {
        if (!isDetectionEnabled || isPaused) return;

        // 터치/클릭 입력 처리
        if (Input.GetMouseButtonDown(0))
        {
            // UI 클릭은 무시
            //if (EventSystem.current.IsPointerOverGameObject())
                //return;

            Vector2 clickPosition = Input.mousePosition;
            CheckDifference(clickPosition);
        }

        if (Input.GetKeyDown(KeyCode.F1))
        {
            ShowAllDifferences();
        }
    }

    private void Awake()
    {
        EnsureHintStars();
    }

    private void EnsureHintStars()
    {
        if (img_HintStar == null) return;

        if (img_HintStar_Original != null) return;

        // 기존 별을 복제해서 "원본 이미지용" 별을 하나 더 만든다.
        img_HintStar_Original = Instantiate(img_HintStar, img_HintStar.parent);
        img_HintStar_Original.name = $"{img_HintStar.name}_Original";
        img_HintStar_Original.gameObject.SetActive(false);
    }

    /// <summary>
    /// 차이점 감지 활성화
    /// </summary>
    public void EnableDetection()
    {
        isDetectionEnabled = true;
        foundDifferences = 0;
        
        // 차이점 플래그 초기화
        if (foundDifferenceFlags == null || foundDifferenceFlags.Length != totalDifferences)
        {
            foundDifferenceFlags = new bool[totalDifferences];
        }
        
        for (int i = 0; i < foundDifferenceFlags.Length; i++)
        {
            foundDifferenceFlags[i] = false;
        }
    }
    
    /// <summary>
    /// 문제 데이터 설정
    /// </summary>
    public void SetQuestionData(QuestionData data)
    {
        currentQuestionData = data;
        
        if (data != null)
        {
            totalDifferences = data.totalDifferences;
            useTestPosition = false;
        }
        else
        {
            useTestPosition = true;
            totalDifferences = 1;
        }
    }

    /// <summary>
    /// 차이점 감지 비활성화
    /// </summary>
    public void DisableDetection()
    {
        isDetectionEnabled = false;
    }

    /// <summary>
    /// 차이점 감지 일시정지
    /// </summary>
    public void PauseDetection()
    {
        isPaused = true;
    }

    /// <summary>
    /// 차이점 감지 재개
    /// </summary>
    public void ResumeDetection()
    {
        isPaused = false;
    }

    /// <summary>
    /// 차이점 감지가 일시정지 상태인지 확인
    /// </summary>
    public bool IsPaused()
    {
        return isPaused;
    }

    /// <summary>
    /// 클릭 위치에서 차이점 확인
    /// </summary>
    private void CheckDifference(Vector2 screenPosition)
    {
        if (imageManager == null) return;

        Image originalImg = imageManager.GetOriginalImage();
        Image differenceImg = imageManager.GetDifferenceImage();
        Image clickedImage = null;
        Vector2 localPoint = Vector2.zero;

        // 원본 이미지 영역 확인
        if (originalImg != null && IsPointInImage(screenPosition, originalImg))
        {
            clickedImage = originalImg;
            localPoint = ScreenToLocalPoint(screenPosition, originalImg);
        }
        // 차이 이미지 영역 확인
        else if (differenceImg != null && IsPointInImage(screenPosition, differenceImg))
        {
            clickedImage = differenceImg;
            localPoint = ScreenToLocalPoint(screenPosition, differenceImg);
        }
        else
        {
            //
            return;
        }

        // 정규화된 좌표로 변환 (0~1)
        Vector2 normalizedPoint = LocalToNormalized(localPoint, clickedImage);
        
        // 클릭한 스크린 좌표 저장 (파티클용)
        lastClickScreenPosition = screenPosition;
        
        // 차이점 확인
        if (useTestPosition && currentQuestionData == null)
        {
            // 테스트 위치 사용
            Vector2 testNormalized = LocalToNormalized(testDifferencePosition, clickedImage);
            float distance = Vector2.Distance(normalizedPoint, testNormalized);
            float radius = defaultDetectionRadius / Mathf.Max(clickedImage.rectTransform.rect.width, clickedImage.rectTransform.rect.height);
            
                if (distance <= radius)
                {
                    // 이미 찾은 차이점인지 확인
                    if (foundDifferenceFlags != null && foundDifferenceFlags.Length > 0 && foundDifferenceFlags[0])
                    {
                        return;
                    }
                
                    OnDifferenceFound(normalizedPoint, 0);
                }
            else
            {
                // 틀린 클릭 위치에 파티클 재생
                PlayParticle_ClickPos(screenPosition, false);
                // 틀린 클릭 이벤트 발생
                OnWrongClick?.Invoke();
            }
        }
        else if (currentQuestionData != null)
        {
            // JSON 데이터 사용
            bool found = false;
            bool alreadyFound = false;
            int foundIndex = -1;
            
            // 먼저 이미 찾은 차이점인지 확인
            for (int i = 0; i < currentQuestionData.differences.Count; i++)
            {
                if (foundDifferenceFlags != null && i < foundDifferenceFlags.Length && foundDifferenceFlags[i])
                {
                    DifferencePoint diffPoint = currentQuestionData.differences[i];
                    Vector2 diffPos = new Vector2(diffPoint.x, diffPoint.y);
                    float distance = Vector2.Distance(normalizedPoint, diffPos);
                    
                    if (distance <= FIXED_DETECTION_RADIUS)
                    {
                        alreadyFound = true;
                        foundIndex = i;
                        break;
                    }
                }
            }
            
            // 이미 찾은 차이점을 클릭한 경우
            if (alreadyFound)
            {
                return;
            }
            
            // 새로운 차이점 찾기
            for (int i = 0; i < currentQuestionData.differences.Count; i++)
            {
                if (foundDifferenceFlags != null && i < foundDifferenceFlags.Length && foundDifferenceFlags[i]) 
                    continue; // 이미 찾은 차이점은 스킵
                
                DifferencePoint diffPoint = currentQuestionData.differences[i];
                Vector2 diffPos = new Vector2(diffPoint.x, diffPoint.y);
                float distance = Vector2.Distance(normalizedPoint, diffPos);
                
                if (distance <= FIXED_DETECTION_RADIUS)
                {
                    // 정규화된 좌표 사용 (차이점의 정확한 위치)
                    Vector2 diffPos_New = new Vector2(diffPoint.x, diffPoint.y);
                    OnDifferenceFound(diffPos_New, i);
                    found = true;
                    break;
                }
            }
            
            if (!found)
            {
                // 틀린 클릭 위치에 파티클 재생
                PlayParticle_ClickPos(screenPosition, false);
                // 틀린 클릭 이벤트 발생
                OnWrongClick?.Invoke();
            }
        }
    }
    
    /// <summary>
    /// 로컬 좌표를 정규화된 좌표(0~1)로 변환
    /// </summary>
    private Vector2 LocalToNormalized(Vector2 localPoint, Image image)
    {
        RectTransform rect = image.rectTransform;
        float normalizedX = (localPoint.x + rect.rect.width * 0.5f) / rect.rect.width;
        float normalizedY = (localPoint.y + rect.rect.height * 0.5f) / rect.rect.height;
        return new Vector2(normalizedX, normalizedY);
    }

    /// <summary>
    /// 스크린 좌표가 이미지 영역 안에 있는지 확인
    /// </summary>
    private bool IsPointInImage(Vector2 screenPoint, Image image)
    {
        RectTransform rectTransform = image.rectTransform;
        return RectTransformUtility.RectangleContainsScreenPoint(rectTransform, screenPoint, null);
    }

    /// <summary>
    /// 스크린 좌표를 이미지 로컬 좌표로 변환
    /// </summary>
    private Vector2 ScreenToLocalPoint(Vector2 screenPoint, Image image)
    {
        RectTransform rectTransform = image.rectTransform;
        Vector2 localPoint;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, null, out localPoint);
        return localPoint;
    }


    /// <summary>
    /// 차이점을 찾았을 때
    /// </summary>
    private void OnDifferenceFound(Vector2 normalizedPosition, int differenceIndex)
    {
        if (foundDifferences >= totalDifferences) return;
        
        // 이미 찾은 차이점인지 확인
        if (differenceIndex >= 0 && differenceIndex < foundDifferenceFlags.Length)
        {
            if (foundDifferenceFlags[differenceIndex])
            {
                return;
            }
            foundDifferenceFlags[differenceIndex] = true;
        }

        foundDifferences++;

        // 차이점 찾음 사운드 재생
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlaySFX(SFXType.DifferenceFound);
        }

        // 클릭한 위치에 파티클 재생
        PlayParticle_ClickPos(lastClickScreenPosition);

        // 양쪽 이미지 모두에 마커 표시
        ShowMarkerOnBothImages(normalizedPosition);

        // 모든 차이점을 찾았는지 확인
        if (foundDifferences >= totalDifferences)
        {
            OnAllDifferencesFound?.Invoke();
        }
    }

    /// <summary>
    /// 양쪽 이미지 모두에 마커 표시
    /// </summary>
    private void ShowMarkerOnBothImages(Vector2 normalizedPosition)
    {
        if (imageManager == null) return;

        Image originalImg = imageManager.GetOriginalImage();
        Image differenceImg = imageManager.GetDifferenceImage();

        // 원본 이미지에 마커 표시
        if (originalImg != null)
        {
            ShowMarkerAtNormalizedPosition(normalizedPosition, originalImg);
        }

        // 차이 이미지에 마커 표시
        if (differenceImg != null)
        {
            ShowMarkerAtNormalizedPosition(normalizedPosition, differenceImg);
        }
    }

    /// <summary>
    /// 정규화된 좌표로 마커 표시
    /// </summary>
    private void ShowMarkerAtNormalizedPosition(Vector2 normalizedPosition, Image image)
    {
        if (markerPrefab == null || markerParent == null) return;

        // 정규화된 좌표를 로컬 좌표로 변환
        Vector2 localPoint = NormalizedToLocal(normalizedPosition, image);
        
        // 로컬 좌표를 스크린 좌표로 변환
        Vector2 screenPoint = LocalToScreen(localPoint, image);
        
        // 마커 생성
        GameObject marker = Instantiate(markerPrefab, markerParent);
        
        // 스크린 좌표를 Canvas 로컬 좌표로 변환
        RectTransform canvasRect = markerParent.GetComponentInParent<Canvas>().GetComponent<RectTransform>();
        Vector2 canvasLocalPoint;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPoint, null, out canvasLocalPoint);
        
        marker.transform.localPosition = canvasLocalPoint;
    }

    /// <summary>
    /// 정규화된 좌표를 로컬 좌표로 변환
    /// </summary>
    private Vector2 NormalizedToLocal(Vector2 normalized, Image image)
    {
        RectTransform rect = image.rectTransform;
        float localX = (normalized.x * rect.rect.width) - (rect.rect.width * 0.5f);
        float localY = (normalized.y * rect.rect.height) - (rect.rect.height * 0.5f);
        return new Vector2(localX, localY);
    }

    /// <summary>
    /// 로컬 좌표를 스크린 좌표로 변환
    /// </summary>
    private Vector2 LocalToScreen(Vector2 localPoint, Image image)
    {
        RectTransform rect = image.rectTransform;
        Vector2 worldPoint = rect.TransformPoint(localPoint);
        return RectTransformUtility.WorldToScreenPoint(null, worldPoint);
    }

    /// <summary>
    /// 차이점 마커 표시 (기존 메서드, 호환성 유지)
    /// </summary>
    private void ShowMarker(Vector2 screenPosition)
    {
        if (markerPrefab != null && markerParent != null)
        {
            GameObject marker = Instantiate(markerPrefab, markerParent);
            
            // 스크린 좌표를 월드 좌표로 변환
            RectTransform canvasRect = markerParent.GetComponentInParent<Canvas>().GetComponent<RectTransform>();
            Vector2 localPoint;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPosition, null, out localPoint);
            
            marker.transform.localPosition = localPoint;
        }
    }

    /// <summary>
    /// 차이점 위치 설정 (테스트용, 나중에 데이터로 대체)
    /// </summary>
    public void SetDifferencePosition(Vector2 position)
    {
        testDifferencePosition = position;
    }

    /// <summary>
    /// 차이점 개수 설정
    /// </summary>
    public void SetTotalDifferences(int count)
    {
        totalDifferences = count;
    }

    /// <summary>
    /// 모든 차이점 위치 표시 (버튼용)
    /// </summary>
    public void ShowAllDifferences()
    {
        if (imageManager == null) return;

        Image originalImg = imageManager.GetOriginalImage();
        Image differenceImg = imageManager.GetDifferenceImage();

        if (originalImg == null || differenceImg == null)
        {
            Debug.LogWarning("이미지가 할당되지 않았습니다.");
            return;
        }

        // 기존 마커 제거
        ClearAllMarkers();

        if (useTestPosition && currentQuestionData == null)
        {
            // 테스트 위치를 정규화된 좌표로 변환
            Vector2 normalizedPos = LocalToNormalized(testDifferencePosition, originalImg);
            ShowMarkerOnBothImages(normalizedPos);
        }
        else if (currentQuestionData != null)
        {
            // JSON 데이터의 모든 차이점 표시
            foreach (var diffPoint in currentQuestionData.differences)
            {
                ShowDifferenceAtNormalizedPosition(diffPoint, originalImg, differenceImg);
            }
        }
    }

    /// <summary>
    /// 힌트 애니메이션 실행 (힌트 버튼에서 차이점 위치로 이동)
    /// </summary>
    public void PlayHintAnimation(RectTransform hintButtonRect)
    {
        if (img_HintStar == null || hintButtonRect == null)
        {
            Debug.LogWarning("img_HintStar 또는 hintButtonRect가 할당되지 않았습니다!");
            return;
        }

        EnsureHintStars();

        // 애니메이션 진행 중이면 중복 호출 차단
        if (hintAnimationInProgress)
        {
            return;
        }

        if (imageManager == null) return;

        Image originalImg = imageManager.GetOriginalImage();
        Image differenceImg = imageManager.GetDifferenceImage();
        if (originalImg == null || differenceImg == null)
        {
            Debug.LogWarning("이미지가 할당되지 않았습니다.");
            return;
        }

        // 이미 모든 차이점을 찾았으면 표시하지 않음
        if (foundDifferences >= totalDifferences)
        {
            return;
        }

        // 찾지 못한 차이점 목록 생성
        List<int> unfoundIndices = new List<int>();
        
        if (useTestPosition && currentQuestionData == null)
        {
            // 테스트 모드에서는 이미 찾았는지 확인
            if (foundDifferenceFlags == null || foundDifferenceFlags.Length == 0 || !foundDifferenceFlags[0])
            {
                unfoundIndices.Add(0);
            }
        }
        else if (currentQuestionData != null)
        {
            for (int i = 0; i < currentQuestionData.differences.Count; i++)
            {
                if (foundDifferenceFlags == null || i >= foundDifferenceFlags.Length || !foundDifferenceFlags[i])
                {
                    unfoundIndices.Add(i);
                }
            }
        }

        // 찾지 못한 차이점이 없으면 리턴
        if (unfoundIndices.Count == 0)
        {
            return;
        }

        // 랜덤하게 하나 선택
        int randomIndex = unfoundIndices[Random.Range(0, unfoundIndices.Count)];
        Vector2 normalizedPos;

        if (useTestPosition && currentQuestionData == null)
        {
            normalizedPos = LocalToNormalized(testDifferencePosition, differenceImg);
        }
        else
        {
            DifferencePoint diffPoint = currentQuestionData.differences[randomIndex];
            normalizedPos = new Vector2(diffPoint.x, diffPoint.y);
        }
        
        // img_HintStar의 부모 RectTransform 찾기 (공통 부모)
        RectTransform hintStarParent = img_HintStar.parent as RectTransform;
        if (hintStarParent == null)
        {
            Debug.LogWarning("img_HintStar의 부모를 찾을 수 없습니다!");
            return;
        }

        // Canvas 찾기
        Canvas canvas = img_HintStar.GetComponentInParent<Canvas>();
        if (canvas == null)
        {
            Debug.LogWarning("Canvas를 찾을 수 없습니다!");
            return;
        }

        Camera canvasCamera = canvas.worldCamera;

        // 힌트 버튼의 위치를 hintStarParent 기준 로컬 좌표로 변환
        Vector2 startCanvasPos;
        if (hintButtonRect.parent == hintStarParent)
        {
            // 같은 부모를 가지고 있으면 직접 사용
            startCanvasPos = hintButtonRect.localPosition;
        }
        else
        {
            // 다른 부모를 가지고 있으면 변환
            Vector2 hintButtonWorldPos = hintButtonRect.position;
            Vector2 hintButtonScreenPos = RectTransformUtility.WorldToScreenPoint(canvasCamera, hintButtonWorldPos);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(hintStarParent, hintButtonScreenPos, canvasCamera, out startCanvasPos);
        }

        // 원본/차이 이미지 각각의 목표 좌표 계산
        (Vector2 targetOriginal, Vector2 screenOriginal) = GetHintTargetOnCanvas(originalImg, normalizedPos, hintStarParent, canvasCamera);
        (Vector2 targetDiff, Vector2 screenDiff) = GetHintTargetOnCanvas(differenceImg, normalizedPos, hintStarParent, canvasCamera);

        hintAnimationInProgress = true;
        int remaining = 2;
        System.Action onOneComplete = () =>
        {
            remaining--;
            if (remaining <= 0)
            {
                hintAnimationInProgress = false;
            }
        };

        // 원본 이미지로 별 1개
        PlaySingleHintStarAnimation(
            img_HintStar_Original != null ? img_HintStar_Original : img_HintStar,
            startCanvasPos,
            targetOriginal,
            onComplete: onOneComplete);

        // 차이 이미지로 별 1개 (기존 별 사용) + 파티클(기존 동작 유지: 1회만)
        PlaySingleHintStarAnimation(
            img_HintStar,
            startCanvasPos,
            targetDiff,
            onComplete: () =>
            {
                PlayHintParticleAt(hintStarParent, targetDiff, screenDiff, canvasCamera);
                onOneComplete?.Invoke();
            });
    }

    private (Vector2 targetCanvasPos, Vector2 targetScreenPos) GetHintTargetOnCanvas(
        Image targetImage,
        Vector2 normalizedPos,
        RectTransform hintStarParent,
        Camera canvasCamera)
    {
        // 정규화된 좌표를 타겟 이미지 로컬 좌표로 변환
        Vector2 localPoint = NormalizedToLocal(normalizedPos, targetImage);

        // 로컬 -> 월드 -> 스크린
        Vector2 worldPos = targetImage.rectTransform.TransformPoint(localPoint);
        Vector2 screenPos = RectTransformUtility.WorldToScreenPoint(canvasCamera, worldPos);

        // 스크린 -> hintStarParent 로컬
        Vector2 canvasLocalPos;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(hintStarParent, screenPos, canvasCamera, out canvasLocalPos);

        return (canvasLocalPos, screenPos);
    }

    private void PlaySingleHintStarAnimation(
        RectTransform star,
        Vector2 startCanvasPos,
        Vector2 targetCanvasPos,
        System.Action onComplete)
    {
        if (star == null) return;

        // 기존 트윈 제거 후 시작
        star.DOKill();
        star.gameObject.SetActive(true);
        star.localPosition = startCanvasPos;

        float animationDuration = 0.8f;
        Vector2 finalTargetPos = targetCanvasPos;

        star.DOLocalMove(finalTargetPos, animationDuration)
            .SetEase(Ease.InOutQuad)
            .SetTarget(star)
            .OnComplete(() =>
            {
                if (star != null)
                {
                    star.gameObject.SetActive(false);
                }
                onComplete?.Invoke();
            });
    }

    private void PlayHintParticleAt(
        RectTransform hintStarParent,
        Vector2 targetCanvasPos,
        Vector2 targetScreenPos,
        Camera canvasCamera)
    {
        if (particle_Correct == null) return;

        RectTransform particleRect = particle_Correct.GetComponent<RectTransform>();
        if (particleRect != null)
        {
            // UI 파티클인 경우
            particleRect.localPosition = targetCanvasPos;
        }
        else
        {
            // 일반 파티클인 경우 (월드 좌표로 변환)
            Vector3 worldPoint;
            RectTransformUtility.ScreenPointToWorldPointInRectangle(hintStarParent, targetScreenPos, canvasCamera, out worldPoint);
            particle_Correct.transform.position = worldPoint;
        }

        particle_Correct.gameObject.SetActive(true);
        particle_Correct.Play();
    }

    /// <summary>
    /// 찾지 못한 차이점 중 하나만 3초간 표시
    /// </summary>
    public void ShowOneUnfoundDifference()
    {
        if (imageManager == null) return;

        Image originalImg = imageManager.GetOriginalImage();
        Image differenceImg = imageManager.GetDifferenceImage();

        if (originalImg == null || differenceImg == null)
        {
            Debug.LogWarning("이미지가 할당되지 않았습니다.");
            return;
        }

        // 이미 모든 차이점을 찾았으면 표시하지 않음
        if (foundDifferences >= totalDifferences)
        {
            return;
        }

        // 찾지 못한 차이점 목록 생성
        List<int> unfoundIndices = new List<int>();
        
        if (useTestPosition && currentQuestionData == null)
        {
            // 테스트 모드에서는 이미 찾았는지 확인
            if (foundDifferenceFlags == null || foundDifferenceFlags.Length == 0 || !foundDifferenceFlags[0])
            {
                unfoundIndices.Add(0);
            }
        }
        else if (currentQuestionData != null)
        {
            for (int i = 0; i < currentQuestionData.differences.Count; i++)
            {
                if (foundDifferenceFlags == null || i >= foundDifferenceFlags.Length || !foundDifferenceFlags[i])
                {
                    unfoundIndices.Add(i);
                }
            }
        }

        // 찾지 못한 차이점이 없으면 리턴
        if (unfoundIndices.Count == 0)
        {
            return;
        }

        // 랜덤하게 하나 선택
        int randomIndex = unfoundIndices[Random.Range(0, unfoundIndices.Count)];
        Vector2 normalizedPos;

        if (useTestPosition && currentQuestionData == null)
        {
            normalizedPos = LocalToNormalized(testDifferencePosition, originalImg);
        }
        else
        {
            DifferencePoint diffPoint = currentQuestionData.differences[randomIndex];
            normalizedPos = new Vector2(diffPoint.x, diffPoint.y);
        }

        // 임시 마커 표시 (3초 후 제거)
        StartCoroutine(ShowTemporaryMarker(normalizedPos, originalImg, differenceImg, 3f));
    }

    /// <summary>
    /// 임시 마커를 일정 시간 동안 표시 후 제거
    /// </summary>
    private IEnumerator ShowTemporaryMarker(Vector2 normalizedPosition, Image originalImg, Image differenceImg, float duration)
    {
        // 기존 임시 마커 제거
        ClearTemporaryMarkers();

        // 양쪽 이미지에 마커 표시
        GameObject marker1 = CreateMarkerAtNormalizedPosition(normalizedPosition, originalImg);
        GameObject marker2 = CreateMarkerAtNormalizedPosition(normalizedPosition, differenceImg);

        if (marker1 != null) temporaryMarkers.Add(marker1);
        if (marker2 != null) temporaryMarkers.Add(marker2);

        // duration 초 대기
        yield return new WaitForSeconds(duration);

        // 임시 마커 제거
        ClearTemporaryMarkers();
    }

    /// <summary>
    /// 정규화된 좌표에 마커를 생성하고 반환
    /// </summary>
    private GameObject CreateMarkerAtNormalizedPosition(Vector2 normalizedPosition, Image image)
    {
        if (markerPrefab == null || markerParent == null || image == null) return null;

        // 정규화된 좌표를 로컬 좌표로 변환
        Vector2 localPoint = NormalizedToLocal(normalizedPosition, image);
        
        // 로컬 좌표를 스크린 좌표로 변환
        Vector2 screenPoint = LocalToScreen(localPoint, image);
        
        // 마커 생성
        GameObject marker = Instantiate(markerPrefab, markerParent);
        
        // 스크린 좌표를 Canvas 로컬 좌표로 변환
        RectTransform canvasRect = markerParent.GetComponentInParent<Canvas>().GetComponent<RectTransform>();
        Vector2 canvasLocalPoint;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPoint, null, out canvasLocalPoint);
        
        marker.transform.localPosition = canvasLocalPoint;
        
        return marker;
    }

    /// <summary>
    /// 임시 마커만 제거
    /// </summary>
    private void ClearTemporaryMarkers()
    {
        foreach (var marker in temporaryMarkers)
        {
            if (marker != null)
            {
                Destroy(marker);
            }
        }
        temporaryMarkers.Clear();
    }

    /// <summary>
    /// 정규화된 좌표로 차이점 표시
    /// </summary>
    private void ShowDifferenceAtNormalizedPosition(DifferencePoint diffPoint, Image originalImg, Image differenceImg)
    {
        Vector2 normalizedPos = new Vector2(diffPoint.x, diffPoint.y);
        
        // 양쪽 이미지 모두에 마커 표시
        ShowMarkerAtNormalizedPosition(normalizedPos, originalImg);
        ShowMarkerAtNormalizedPosition(normalizedPos, differenceImg);
    }

    /// <summary>
    /// 로컬 좌표로 차이점 표시
    /// </summary>
    private void ShowDifferenceAtPosition(Vector2 localPosition, Image originalImg, Image differenceImg)
    {
        Vector2 screenPointOriginal = LocalToScreen(localPosition, originalImg);
        Vector2 screenPointDiff = LocalToScreen(localPosition, differenceImg);

        ShowMarker(screenPointOriginal);
        ShowMarker(screenPointDiff);
    }

    /// <summary>
    /// 모든 마커 제거
    /// </summary>
    public void ClearAllMarkers()
    {
        // 임시 마커 제거
        ClearTemporaryMarkers();

        // 일반 마커 제거
        if (markerParent != null)
        {
            foreach (Transform child in markerParent)
            {
                Destroy(child.gameObject);
            }
        }
    }

    private void PlayParticle_ClickPos(Vector2 screenPosition, bool isCorrect = true)
    {
        ParticleSystem particle = isCorrect ? particle_Correct : particle_Wrong;

        if (particle == null) return;

        // Canvas 찾기
        Canvas canvas = markerParent.GetComponentInParent<Canvas>();

        // 스크린 좌표를 Canvas 로컬 좌표로 변환
        RectTransform canvasRect = canvas.GetComponent<RectTransform>();
        Vector2 canvasLocalPoint;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPosition, null, out canvasLocalPoint);

        // 파티클의 부모가 Canvas인지 확인하고 위치 설정
        RectTransform particleRect = particle.GetComponent<RectTransform>();
        if (particleRect != null)
        {
            // UI 파티클인 경우
            particleRect.localPosition = canvasLocalPoint;
        }
        else
        {
            // 일반 파티클인 경우 (월드 좌표로 변환)
            Vector3 worldPoint;
            RectTransformUtility.ScreenPointToWorldPointInRectangle(canvasRect, screenPosition, null, out worldPoint);
            particle.transform.position = worldPoint;
        }

        // 파티클 활성화 및 재생
        particle.gameObject.SetActive(true);
        particle.Play();

        if (!isCorrect)
            ShakeGUI_Center();
    }

    private void ShakeGUI_Center()
    {
        if (rect_GUI_Center == null) return;

        // 기존 쉐이크 애니메이션 중지
        rect_GUI_Center.DOKill();

        // 원래 위치 저장
        Vector3 originalPosition = rect_GUI_Center.localPosition;

        // UI 쉐이크 (0.3초, 강도 10, 진동 10, 페이드아웃)
        rect_GUI_Center.DOShakeAnchorPos(0.1f, 5f, 5, 90f, true, true, ShakeRandomnessMode.Harmonic)
            .SetEase(Ease.OutQuad)
            .OnComplete(() => {
                // 쉐이크 후 원래 위치로 복귀
                rect_GUI_Center.localPosition = originalPosition;
            });
    }
}

