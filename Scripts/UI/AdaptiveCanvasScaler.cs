using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 화면 비율·짧은 변 길이에 따라 CanvasScaler.matchWidthOrHeight 를 자동 조정합니다.
/// iPad 세로(가로가 세로보다 짧음)도 태블릿으로 인식합니다.
/// </summary>
[RequireComponent(typeof(CanvasScaler))]
[DisallowMultipleComponent]
public class AdaptiveCanvasScaler : MonoBehaviour
{
    [SerializeField] CanvasScaler canvasScaler;

    [Header("Match (0=Width, 1=Height)")]
    [SerializeField] float portraitMatch = 0f;
    [SerializeField] float narrowPortraitMatch = 0.45f;
    [SerializeField] float tabletPortraitMatch = 0.85f;
    [SerializeField] float landscapeMatch = 1f;

    [Header("Aspect")]
    [SerializeField] float landscapeAspectThreshold = 1f;
    [Tooltip("이 비율 이상(세로 화면)이면 태블릿 세로로 간주합니다. iPad 세로 약 0.65~0.75")]
    [SerializeField] float tabletPortraitAspectThreshold = 0.62f;
    [Tooltip("이 비율 이하의 좁은 세로 화면은 narrowPortraitMatch")]
    [SerializeField] float narrowPortraitAspectThreshold = 0.42f;

    [Header("Tablet")]
    [Tooltip("짧은 변(픽셀)이 이 값 이상이면 태블릿 후보로 봅니다.")]
    [SerializeField] int tabletMinShortSidePixels = 600;

    [Header("Debug")]
    [SerializeField] bool logOnApply;

    Vector2Int lastScreenSize;

    void Awake()
    {
        if (canvasScaler == null)
            canvasScaler = GetComponent<CanvasScaler>();

        Apply();
    }

    void OnEnable() => Apply();

    void OnRectTransformDimensionsChange()
    {
        var size = new Vector2Int(Screen.width, Screen.height);
        if (size == lastScreenSize)
            return;

        lastScreenSize = size;
        Apply();
    }

    void Apply()
    {
        if (canvasScaler == null
            || canvasScaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize)
        {
            return;
        }

        Vector2 reference = canvasScaler.referenceResolution;
        if (reference.x <= 0f || reference.y <= 0f)
            return;

        int screenW = Screen.width;
        int screenH = Screen.height;
        float screenAspect = screenW / (float)screenH;
        float referenceAspect = reference.x / reference.y;
        int shortSide = Mathf.Min(screenW, screenH);

        bool isLandscape = screenAspect >= landscapeAspectThreshold;
        bool isTablet = shortSide >= tabletMinShortSidePixels;
        bool isTabletPortrait = !isLandscape
            && isTablet
            && screenAspect >= tabletPortraitAspectThreshold;

        float match;

        if (isLandscape)
        {
            match = landscapeMatch;
        }
        else if (isTabletPortrait)
        {
            float t = Mathf.InverseLerp(
                tabletPortraitAspectThreshold,
                landscapeAspectThreshold,
                screenAspect);
            match = Mathf.Lerp(tabletPortraitMatch, landscapeMatch, t);
        }
        else if (screenAspect <= narrowPortraitAspectThreshold)
        {
            match = narrowPortraitMatch;
        }
        else
        {
            float t = Mathf.InverseLerp(
                referenceAspect,
                narrowPortraitAspectThreshold,
                screenAspect);
            match = Mathf.Lerp(portraitMatch, narrowPortraitMatch, t);
        }

        canvasScaler.matchWidthOrHeight = Mathf.Clamp01(match);

        if (logOnApply)
        {
        }
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        if (canvasScaler == null)
            canvasScaler = GetComponent<CanvasScaler>();

        if (isActiveAndEnabled)
            Apply();
    }
#endif
}
