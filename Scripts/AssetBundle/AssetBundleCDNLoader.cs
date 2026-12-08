using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// CDN 에셋번들 다운로드와 IndexedDB(WebGL) / 메모리(에디터) 캐시.
/// WebGL 콜백은 요청 ID로 구분한다.
/// </summary>
public class AssetBundleCDNLoader : MonoBehaviour
{
    public static AssetBundleCDNLoader Instance { get; private set; }

    const int MaxBundleBytes = 100 * 1024 * 1024;

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    static extern void DownloadAndSaveBundle(string cdnUrl, string bundleName, string requestId);

    [DllImport("__Internal", EntryPoint = "LoadBundleFromStorage")]
    static extern void LoadBundleFromStorageJs(string bundleName, string requestId);

    [DllImport("__Internal")]
    static extern void BundleFree(IntPtr ptr);

    [DllImport("__Internal")]
    static extern int CheckBundleExists(string bundleName);

    [DllImport("__Internal")]
    static extern void DeleteBundleFromStorage(string bundleName);

    [DllImport("__Internal")]
    static extern void ClearAllBundles_JS();
#endif

    struct PendingCallbacks
    {
        public Action<string, int> OnDownloadSuccess;
        public Action<string, byte[]> OnLoadSuccess;
        public Action<string, string> OnError;
        public string BundleName;
    }

    readonly Dictionary<string, PendingCallbacks> pendingByRequestId =
        new Dictionary<string, PendingCallbacks>();

    readonly Dictionary<string, AssetBundle> loadedBundles = new Dictionary<string, AssetBundle>();

#if !UNITY_WEBGL || UNITY_EDITOR
    readonly Dictionary<string, byte[]> editorDownloadedBundles = new Dictionary<string, byte[]>();
#endif

    int nextRequestId;

    void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
            Destroy(gameObject);
    }

    static AssetBundleCDNLoader EnsureInstance()
    {
        if (Instance != null)
            return Instance;

        var go = new GameObject(nameof(AssetBundleCDNLoader));
        Instance = go.AddComponent<AssetBundleCDNLoader>();
        return Instance;
    }

    string RegisterRequest(string bundleName, PendingCallbacks callbacks)
    {
        nextRequestId++;
        string requestId = nextRequestId.ToString();
        callbacks.BundleName = bundleName;
        pendingByRequestId[requestId] = callbacks;
        return requestId;
    }

    bool TryTakePending(string requestId, out PendingCallbacks callbacks)
    {
        if (pendingByRequestId.TryGetValue(requestId, out callbacks))
        {
            pendingByRequestId.Remove(requestId);
            return true;
        }

        callbacks = default;
        return false;
    }

    static bool TryParseParts(string data, int minParts, out string[] parts)
    {
        parts = string.IsNullOrEmpty(data) ? null : data.Split('|');
        return parts != null && parts.Length >= minParts;
    }

    /// <summary>JS → requestId|bundleName|fileSize</summary>
    public void OnDownloadComplete(string data)
    {
        if (!TryParseParts(data, 2, out string[] parts))
        {
            Debug.LogError($"[AssetBundleCDNLoader] Invalid download complete payload: {data}");
            return;
        }

        string requestId = parts[0];
        string bundleName = parts[1];
        int fileSize = parts.Length > 2 && int.TryParse(parts[2], out int parsed) ? parsed : 0;

        if (!TryTakePending(requestId, out PendingCallbacks pending))
        {
            Debug.LogWarning($"[AssetBundleCDNLoader] Download callback missing for request {requestId}");
            return;
        }

        pending.OnDownloadSuccess?.Invoke(bundleName, fileSize);
    }

    /// <summary>JS → requestId|bundleName|error</summary>
    public void OnDownloadError(string data)
    {
        if (!TryParseParts(data, 2, out string[] parts))
        {
            Debug.LogError($"[AssetBundleCDNLoader] Invalid download error payload: {data}");
            return;
        }

        string requestId = parts[0];
        string bundleName = parts[1];
        string error = parts.Length > 2 ? parts[2] : "Error";

        Debug.LogError($"[AssetBundleCDNLoader] Download failed: {bundleName}, {error}");

        if (!TryTakePending(requestId, out PendingCallbacks pending))
            return;

        pending.OnError?.Invoke(bundleName, error);
    }

    /// <summary>JS → requestId|bundleName|ptr|size (JS가 _malloc한 버퍼)</summary>
    public void OnLoadComplete(string data)
    {
        if (!TryParseParts(data, 4, out string[] parts))
        {
            Debug.LogError($"[AssetBundleCDNLoader] Invalid load complete payload: {data}");
            return;
        }

        string requestId = parts[0];
        string bundleName = parts[1];
        if (!long.TryParse(parts[2], out long ptrValue) || !int.TryParse(parts[3], out int size))
        {
            Debug.LogError($"[AssetBundleCDNLoader] Invalid ptr/size in payload: {data}");
            if (TryTakePending(requestId, out PendingCallbacks bad))
                bad.OnError?.Invoke(bundleName, "Invalid ptr/size");
            return;
        }

        var dataPtr = new IntPtr(ptrValue);

        try
        {
            if (size <= 0 || size > MaxBundleBytes)
                throw new Exception($"Invalid size: {size}");

            byte[] bytes = new byte[size];
            Marshal.Copy(dataPtr, bytes, 0, size);

            if (!IsValidAssetBundle(bytes))
            {
                string header = System.Text.Encoding.ASCII.GetString(bytes, 0, Math.Min(20, bytes.Length));
                throw new Exception($"Invalid AssetBundle data. Header: {header}");
            }

            if (!TryTakePending(requestId, out PendingCallbacks pending))
            {
                Debug.LogWarning($"[AssetBundleCDNLoader] Load callback missing for request {requestId}");
                return;
            }

            pending.OnLoadSuccess?.Invoke(bundleName, bytes);
        }
        catch (Exception e)
        {
            Debug.LogError($"[AssetBundleCDNLoader] Memory read failed: {bundleName}, {e.Message}");
            if (TryTakePending(requestId, out PendingCallbacks pending))
                pending.OnError?.Invoke(bundleName, e.Message);
        }
        finally
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (dataPtr != IntPtr.Zero)
                BundleFree(dataPtr);
#endif
        }
    }

    /// <summary>JS → requestId|bundleName|error</summary>
    public void OnLoadError(string data)
    {
        if (!TryParseParts(data, 2, out string[] parts))
        {
            Debug.LogError($"[AssetBundleCDNLoader] Invalid load error payload: {data}");
            return;
        }

        string requestId = parts[0];
        string bundleName = parts[1];
        string error = parts.Length > 2 ? parts[2] : "Unknown error";

        Debug.LogError($"[AssetBundleCDNLoader] Load failed: {bundleName}, {error}");

        if (!TryTakePending(requestId, out PendingCallbacks pending))
            return;

        pending.OnError?.Invoke(bundleName, error);
    }

    public void OnDeleteComplete(string bundleName) { }

    public void OnDeleteError(string data)
    {
        if (!TryParseParts(data, 1, out string[] parts))
            return;

        string bundleName = parts[0];
        string error = parts.Length > 1 ? parts[1] : "Unknown error";
        Debug.LogError($"[AssetBundleCDNLoader] Delete failed: {bundleName}, {error}");
    }

    public void OnClearComplete(string result) { }

    public void OnClearError(string error)
    {
        Debug.LogError($"[AssetBundleCDNLoader] Clear all failed: {error}");
    }

    public void OnCheckComplete(string data) { }

    public static void DeleteBundle(string bundleName)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        DeleteBundleFromStorage(bundleName);
#else
        if (Instance != null)
            Instance.editorDownloadedBundles.Remove(bundleName);
#endif
    }

    public static void ClearAllBundles()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        ClearAllBundles_JS();
#else
        Instance?.editorDownloadedBundles.Clear();
#endif
    }

    public static void DownloadBundle(
        string cdnUrl,
        string bundleName,
        Action<string, int> onSuccess,
        Action<string, string> onError)
    {
        if (!string.IsNullOrEmpty(cdnUrl) && cdnUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
        {
            const string error = "HTTP connection is disabled. Only HTTPS URLs are allowed.";
            Debug.LogError($"[AssetBundleCDNLoader] {error}: {cdnUrl}");
            onError?.Invoke(bundleName, error);
            return;
        }

        var loader = EnsureInstance();

#if UNITY_WEBGL && !UNITY_EDITOR
        string requestId = loader.RegisterRequest(bundleName, new PendingCallbacks
        {
            OnDownloadSuccess = onSuccess,
            OnError = onError
        });
        DownloadAndSaveBundle(cdnUrl, bundleName, requestId);
#else
        loader.StartCoroutine(DownloadBundleCoroutine(cdnUrl, bundleName, onSuccess, onError));
#endif
    }

#if !UNITY_WEBGL || UNITY_EDITOR
    static IEnumerator DownloadBundleCoroutine(
        string cdnUrl,
        string bundleName,
        Action<string, int> onSuccess,
        Action<string, string> onError)
    {
        using (UnityWebRequest www = UnityWebRequest.Get(cdnUrl))
        {
            www.SetRequestHeader("User-Agent", "Unity-WebRequest");
            yield return www.SendWebRequest();

            if (www.result != UnityWebRequest.Result.Success)
            {
                string error = www.error ?? "Unknown error";
                Debug.LogError($"[AssetBundleCDNLoader] Editor download failed: {bundleName}, {error}");
                onError?.Invoke(bundleName, error);
                yield break;
            }

            byte[] data = www.downloadHandler.data;
            if (data == null || data.Length == 0)
            {
                onError?.Invoke(bundleName, "Downloaded data is empty.");
                yield break;
            }

            if (!IsValidAssetBundle(data))
            {
                string header = System.Text.Encoding.ASCII.GetString(data, 0, Math.Min(50, data.Length));
                onError?.Invoke(bundleName, $"Invalid AssetBundle data. Header: {header}");
                yield break;
            }

            if (Instance != null)
                Instance.editorDownloadedBundles[bundleName] = data;

            onSuccess?.Invoke(bundleName, data.Length);
        }
    }
#endif

    public static void LoadBundleFromStorage(
        string bundleName,
        Action<string, byte[]> onSuccess,
        Action<string, string> onError)
    {
        var loader = EnsureInstance();

#if UNITY_WEBGL && !UNITY_EDITOR
        string requestId = loader.RegisterRequest(bundleName, new PendingCallbacks
        {
            OnLoadSuccess = onSuccess,
            OnError = onError
        });
        LoadBundleFromStorageJs(bundleName, requestId);
#else
        if (loader.editorDownloadedBundles.TryGetValue(bundleName, out byte[] data))
        {
            onSuccess?.Invoke(bundleName, data);
            return;
        }

        loader.StartCoroutine(LoadFromStreamingAssetsCoroutine(bundleName, onSuccess, onError));
#endif
    }

#if !UNITY_WEBGL || UNITY_EDITOR
    static IEnumerator LoadFromStreamingAssetsCoroutine(
        string bundleName,
        Action<string, byte[]> onSuccess,
        Action<string, string> onError)
    {
        string bundlePath = Path.Combine(Application.streamingAssetsPath, "AssetBundles", bundleName);
        if (!File.Exists(bundlePath))
        {
            onError?.Invoke(bundleName, $"Bundle file not found: {bundlePath}");
            yield break;
        }

        string url = "file://" + bundlePath.Replace('\\', '/');
        using (UnityWebRequest www = UnityWebRequest.Get(url))
        {
            yield return www.SendWebRequest();

            if (www.result != UnityWebRequest.Result.Success)
            {
                onError?.Invoke(bundleName, www.error ?? "Unknown error");
                yield break;
            }

            byte[] data = www.downloadHandler.data;
            if (data == null || data.Length == 0 || !IsValidAssetBundle(data))
            {
                onError?.Invoke(bundleName, "Invalid or empty StreamingAssets bundle.");
                yield break;
            }

            if (Instance != null)
                Instance.editorDownloadedBundles[bundleName] = data;

            onSuccess?.Invoke(bundleName, data);
        }
    }
#endif

    static bool IsValidAssetBundle(byte[] data)
    {
        if (data == null || data.Length < 100)
            return false;

        string header = System.Text.Encoding.ASCII.GetString(data, 0, Math.Min(20, data.Length)).ToLowerInvariant();
        if (header.StartsWith("<!doctype") || header.StartsWith("<html") || header.StartsWith("<?xml"))
            return false;

        return true;
    }

    public static IEnumerator LoadBundleAsync(
        string bundleName,
        Action<string, AssetBundle> onSuccess,
        Action<string, string> onError,
        bool retryOnFailure = true)
    {
        bool isComplete = false;
        AssetBundle loadedBundle = null;
        string errorMessage = null;

        LoadBundleFromStorage(
            bundleName,
            (name, bytes) =>
            {
                if (!IsValidAssetBundle(bytes))
                {
                    errorMessage = "Invalid AssetBundle data.";
                    isComplete = true;
                    return;
                }

                try
                {
                    AssetBundleCreateRequest request = AssetBundle.LoadFromMemoryAsync(bytes);
                    request.completed += _ =>
                    {
                        if (request.assetBundle != null)
                        {
                            loadedBundle = request.assetBundle;
                            if (Instance != null)
                                Instance.loadedBundles[bundleName] = loadedBundle;
                        }
                        else
                        {
                            errorMessage = "AssetBundle creation failed (Failed to decompress data)";
                            Debug.LogError($"[AssetBundleCDNLoader] {errorMessage}: {bundleName}");
                        }

                        isComplete = true;
                    };
                }
                catch (Exception ex)
                {
                    errorMessage = ex.Message;
                    Debug.LogError($"[AssetBundleCDNLoader] {errorMessage}: {bundleName}");
                    isComplete = true;
                }
            },
            (name, error) =>
            {
                errorMessage = error;
                isComplete = true;
            });

        while (!isComplete)
            yield return null;

        if (loadedBundle != null)
            onSuccess?.Invoke(bundleName, loadedBundle);
        else
            onError?.Invoke(bundleName, errorMessage ?? "Unknown error");
    }

    public static AssetBundle GetLoadedBundle(string bundleName)
    {
        if (Instance != null && Instance.loadedBundles.TryGetValue(bundleName, out AssetBundle bundle))
            return bundle;
        return null;
    }

    public static void UnloadBundle(string bundleName, bool unloadAllLoadedObjects = false)
    {
        if (Instance == null || !Instance.loadedBundles.TryGetValue(bundleName, out AssetBundle bundle))
            return;

        if (bundle != null)
            bundle.Unload(unloadAllLoadedObjects);
        Instance.loadedBundles.Remove(bundleName);
    }

    public static void UnloadAllBundles(bool unloadAllLoadedObjects = false)
    {
        if (Instance == null)
            return;

        foreach (var kvp in Instance.loadedBundles)
        {
            if (kvp.Value != null)
                kvp.Value.Unload(unloadAllLoadedObjects);
        }

        Instance.loadedBundles.Clear();
    }

    void OnDestroy()
    {
        UnloadAllBundles(true);
    }
}
