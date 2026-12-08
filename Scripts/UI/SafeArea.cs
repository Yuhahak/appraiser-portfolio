using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
using UnityEngine.Scripting;
#endif

#if UNITY_WEBGL && !UNITY_EDITOR
/// <summary>
/// WebGL 토스 빌드: AITTemplate index.html → unity-bridge.ts 가 window.AppsInToss.SafeAreaInsets 를 노출하고,
/// SafeAreaInsets.jslib 이 get/subscribe 로 RectTransform 에 반영합니다. (문서용 TossSafeAreaInsets 도 jslib에서 지원)
/// jslib 반환은 malloc 포인터이므로 string DllImport 대신 IntPtr + Free 를 사용합니다.
/// (jslib 내부는 Unity 링크 방식상 $ 헬퍼 없이 인라인만 사용)
/// </summary>
[System.Serializable]
public class SafeAreaPayload
{
    public float top;
    public float bottom;
    public float left;
    public float right;
    public float windowWidth;
    public float windowHeight;
}

[Preserve]
public class SafeArea : MonoBehaviour
{
    [DllImport("__Internal")]
    private static extern IntPtr GetSafeAreaInsets();

    [DllImport("__Internal")]
    private static extern void SubscribeSafeArea(string gameObjectName);

    [DllImport("__Internal")]
    private static extern void FreeSafeAreaInsetsBuffer(IntPtr ptr);

    [Header("Content Scale (optional)")]
    [SerializeField] UiUniformScaleRoot contentScaler;

    RectTransform target;
    bool _applying;

    void Start()
    {
        target = GetComponent<RectTransform>();
        Refresh();
        try
        {
            SubscribeSafeArea(gameObject.name);
        }
        catch
        {
            // jslib 미포함 빌드 등
        }
    }

    void OnRectTransformDimensionsChange()
    {
        if (_applying || !isActiveAndEnabled)
            return;

        if (target == null)
            target = GetComponent<RectTransform>();

        Refresh();
    }

    [Preserve]
    public void OnSafeAreaChanged(string json)
    {
        if (string.IsNullOrEmpty(json) || _applying)
            return;

        SafeAreaPayload d = JsonUtility.FromJson<SafeAreaPayload>(json);
        Apply(d);
        ApplyContentScale();
    }

    void Refresh()
    {
        if (_applying)
            return;

        ApplySafeArea();
        ApplyContentScale();
    }

    void ApplySafeArea()
    {
        IntPtr ptr = IntPtr.Zero;
        string json = null;
        try
        {
            ptr = GetSafeAreaInsets();
            if (ptr == IntPtr.Zero) return;
            json = Marshal.PtrToStringUTF8(ptr);
        }
        catch
        {
            return;
        }
        finally
        {
            if (ptr != IntPtr.Zero)
                FreeSafeAreaInsetsBuffer(ptr);
        }

        if (string.IsNullOrEmpty(json)) return;
        SafeAreaPayload d = JsonUtility.FromJson<SafeAreaPayload>(json);
        Apply(d);
    }

    void Apply(SafeAreaPayload d)
    {
        if (target == null || d.windowWidth <= 0 || d.windowHeight <= 0)
            return;

        float axMin = d.left / d.windowWidth;
        float ayMin = d.bottom / d.windowHeight;
        float axMax = 1f - (d.right / d.windowWidth);
        float ayMax = 1f - (d.top / d.windowHeight);

        var nextMin = new Vector2(axMin, ayMin);
        var nextMax = new Vector2(axMax, ayMax);
        if (Approximately(target.anchorMin, nextMin)
            && Approximately(target.anchorMax, nextMax)
            && target.offsetMin == Vector2.zero
            && target.offsetMax == Vector2.zero)
        {
            return;
        }

        _applying = true;
        try
        {
            target.anchorMin = nextMin;
            target.anchorMax = nextMax;
            target.offsetMin = Vector2.zero;
            target.offsetMax = Vector2.zero;
            target.anchoredPosition = Vector2.zero;
            target.localScale = Vector3.one;
        }
        finally
        {
            _applying = false;
        }
    }

    void ApplyContentScale()
    {
        if (contentScaler == null)
            contentScaler = GetComponent<UiUniformScaleRoot>();

        contentScaler?.Apply();
    }

    static bool Approximately(Vector2 a, Vector2 b)
        => Mathf.Approximately(a.x, b.x) && Mathf.Approximately(a.y, b.y);
}
#else
[RequireComponent(typeof(RectTransform))]
public class SafeArea : MonoBehaviour
{
    [Header("Content Scale (optional)")]
    [SerializeField] UiUniformScaleRoot contentScaler;

    RectTransform _panel;
    bool _applying;

    void Awake()
    {
        _panel = GetComponent<RectTransform>();
        Refresh();
    }

    void OnRectTransformDimensionsChange()
    {
        if (_applying || !isActiveAndEnabled)
            return;

        if (_panel == null)
            _panel = GetComponent<RectTransform>();

        Refresh();
    }

    void Refresh()
    {
        if (_applying)
            return;

        ApplySafeArea();
        ApplyContentScale();
    }

    void ApplySafeArea()
    {
        if (_panel == null)
            return;

        Rect safeArea = Screen.safeArea;
        if (Screen.width <= 0 || Screen.height <= 0)
            return;

        Vector2 anchorMin = safeArea.position;
        Vector2 anchorMax = safeArea.position + safeArea.size;

        anchorMin.x /= Screen.width;
        anchorMin.y /= Screen.height;
        anchorMax.x /= Screen.width;
        anchorMax.y /= Screen.height;

        if (Approximately(_panel.anchorMin, anchorMin)
            && Approximately(_panel.anchorMax, anchorMax)
            && _panel.offsetMin == Vector2.zero
            && _panel.offsetMax == Vector2.zero)
        {
            return;
        }

        _applying = true;
        try
        {
            _panel.anchorMin = anchorMin;
            _panel.anchorMax = anchorMax;
            _panel.offsetMin = Vector2.zero;
            _panel.offsetMax = Vector2.zero;
        }
        finally
        {
            _applying = false;
        }
    }

    void ApplyContentScale()
    {
        if (contentScaler == null)
            contentScaler = GetComponent<UiUniformScaleRoot>();

        contentScaler?.Apply();
    }

    static bool Approximately(Vector2 a, Vector2 b)
        => Mathf.Approximately(a.x, b.x) && Mathf.Approximately(a.y, b.y);
}
#endif
