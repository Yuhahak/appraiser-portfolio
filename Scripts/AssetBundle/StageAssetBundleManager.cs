using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// 스테이지별 AssetBundle 관리 (인게임 이미지용)
/// </summary>
public class StageAssetBundleManager : MonoBehaviour
{
    public static StageAssetBundleManager Instance { get; private set; }
    
    [Header("CDN 설정 (WebGL용)")]
    [SerializeField] private string cdnBaseUrl = "https://your-cdn.example.com/appraiser/AssetBundles";
    [SerializeField] string streamingAssetsProductFolder = "Appraiser";
    
    /// <summary>
    /// CDN Base URL 설정 (LobbyManager에서 호출)
    /// </summary>
    public void SetCDNBaseUrl(string url)
    {
        // HTTP 사용 비활성화 (보안상 HTTPS만 허용)
        if (!string.IsNullOrEmpty(url) && url.StartsWith("http://", System.StringComparison.OrdinalIgnoreCase))
        {
            Debug.LogError($"[StageAssetBundleManager] HTTP connection is disabled. Only HTTPS URLs are allowed. Provided URL: {url}");
            return;
        }
        
        cdnBaseUrl = url;
    }
    
    /// <summary>
    /// Application.version을 사용하여 버전 경로를 생성 (예: "1.0.0" -> "v1.0.0")
    /// </summary>
    private string GetVersionPath()
    {
        string version = Application.version;
        // 버전이 비어있으면 기본값 사용
        if (string.IsNullOrEmpty(version))
        {
            version = "1.0.0";
        }
        return $"v{version}";
    }
    
    /// <summary>
    /// StreamingAssets 경로에 앱 버전 세그먼트(v{Application.version})를 끼운다.
    /// 배포 경로에 product 폴더가 있을 때만 적용한다.
    /// </summary>
    private string GetStreamingAssetsPathWithVersion(string relativePath)
    {
        string basePath = Application.streamingAssetsPath.Replace('\\', '/');
        string folder = string.IsNullOrEmpty(streamingAssetsProductFolder)
            ? "Appraiser"
            : streamingAssetsProductFolder.Trim('/');
        string marker = "/" + folder + "/";
        int index = basePath.IndexOf(marker, StringComparison.OrdinalIgnoreCase);

        if (index >= 0)
        {
            string before = basePath.Substring(0, index);
            string after = basePath.Substring(index + marker.Length);
            after = StripLeadingVersionSegment(after);
            string rebuilt = $"{before}{marker}{GetVersionPath()}";
            if (!string.IsNullOrEmpty(after))
                rebuilt += "/" + after.TrimStart('/');
            basePath = rebuilt;
        }

        return System.IO.Path.Combine(basePath, relativePath).Replace('\\', '/');
    }

    static string StripLeadingVersionSegment(string pathAfterProduct)
    {
        if (string.IsNullOrEmpty(pathAfterProduct))
            return string.Empty;

        // v1.0.0/... 또는 숫자로 시작하는 세그먼트는 버전으로 보고 제거
        if (pathAfterProduct.StartsWith("v", StringComparison.OrdinalIgnoreCase))
        {
            int slash = pathAfterProduct.IndexOf('/');
            return slash >= 0 ? pathAfterProduct.Substring(slash + 1) : string.Empty;
        }

        int firstSlash = pathAfterProduct.IndexOf('/');
        if (firstSlash > 0 && char.IsDigit(pathAfterProduct[0]))
            return pathAfterProduct.Substring(firstSlash + 1);

        return pathAfterProduct;
    }

    
    // 로드된 스테이지 번들 저장
    private Dictionary<string, AssetBundle> loadedStageBundles = new Dictionary<string, AssetBundle>();
    
    // 디버그 로그 출력 여부 (번들당 한 번만 출력)
    private Dictionary<string, bool> bundleDebugLogged = new Dictionary<string, bool>();
    
    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            
            // 버전 변경 감지 및 이전 캐시 정리
            CheckVersionAndClearCache();
        }
        else
        {
            Destroy(gameObject);
        }
    }
    
    /// <summary>
    /// 버전 변경 감지 및 이전 캐시 정리
    /// </summary>
    private void CheckVersionAndClearCache()
    {
        string currentVersion = Application.version;
        string savedVersion = PlayerPrefs.GetString("AppVersion", "");
        
        if (!string.IsNullOrEmpty(savedVersion) && savedVersion != currentVersion)
        {
            
            // 메모리에 로드된 번들 모두 언로드
            UnloadAllStageBundles(true);
            
            // IndexedDB/메모리 캐시 모두 삭제
            AssetBundleCDNLoader.ClearAllBundles();
        }
        
        // 현재 버전 저장
        PlayerPrefs.SetString("AppVersion", currentVersion);
        PlayerPrefs.Save();
    }
    
    /// <summary>
    /// 스테이지 AssetBundle 로드 (테마, 스테이지 번호)
    /// theme{themeNumber}_stage{stageNumber} 번들에서 이미지를 로드합니다.
    /// </summary>
    public IEnumerator LoadStageBundle(int themeNumber, int stageNumber, System.Action<bool> onComplete = null)
    {
        string bundleKey = $"theme{themeNumber}_stage{stageNumber}";
        yield return CoLoadThemeBundle(bundleKey, themeNumber, onComplete);
    }

    public IEnumerator LoadThemeStageListBundle(int themeNumber, System.Action<bool> onComplete = null)
    {
        string bundleKey = $"theme{themeNumber}_stagelist";
        if (string.IsNullOrEmpty(bundleKey))
        {
            Debug.LogError($"[StageAssetBundleManager] Invalid bundle name: themeNumber={themeNumber}");
            onComplete?.Invoke(false);
            yield break;
        }

        yield return CoLoadThemeBundle(bundleKey, themeNumber, onComplete);
    }

    /// <summary>
    /// 테마 하위 번들(스테이지/스테이지 목록) 공통 로드: 캐시 → CDN/IndexedDB → StreamingAssets 폴백.
    /// </summary>
    IEnumerator CoLoadThemeBundle(string bundleKey, int themeNumber, System.Action<bool> onComplete)
    {
        if (loadedStageBundles.ContainsKey(bundleKey))
        {
            onComplete?.Invoke(true);
            yield break;
        }

        bool loadSuccess = false;
        AssetBundle loadedBundle = null;

#if UNITY_WEBGL && !UNITY_EDITOR
        yield return AssetBundleCDNLoader.LoadBundleAsync(
            bundleKey,
            (name, bundle) =>
            {
                loadedBundle = bundle;
                loadSuccess = true;
            },
            (name, error) => { });

        if (!loadSuccess)
        {
            string cdnUrl = $"{cdnBaseUrl}/Theme{themeNumber}/{bundleKey}";
            bool downloadComplete = false;
            bool downloadSuccess = false;

            AssetBundleCDNLoader.DownloadBundle(
                cdnUrl,
                bundleKey,
                (name, fileSize) =>
                {
                    downloadSuccess = true;
                    downloadComplete = true;
                },
                (name, error) =>
                {
                    Debug.LogError($"[StageAssetBundleManager] CDN download failed: {bundleKey}, error: {error}");
                    downloadComplete = true;
                });

            while (!downloadComplete)
                yield return null;

            if (downloadSuccess)
            {
                loadSuccess = false;
                loadedBundle = null;
                yield return AssetBundleCDNLoader.LoadBundleAsync(
                    bundleKey,
                    (name, bundle) =>
                    {
                        loadedBundle = bundle;
                        loadSuccess = true;
                    },
                    (name, error) =>
                    {
                        Debug.LogError($"[StageAssetBundleManager] IndexedDB load failed: {bundleKey}, error: {error}");
                    });
            }
        }

        if (loadSuccess && loadedBundle != null)
        {
            loadedStageBundles[bundleKey] = loadedBundle;
            onComplete?.Invoke(true);
            yield break;
        }

        Debug.LogWarning($"[StageAssetBundleManager] CDN load failed, fallback to StreamingAssets: {bundleKey}");
        string relativePath = System.IO.Path.Combine("AssetBundles", $"Theme{themeNumber}", bundleKey).Replace('\\', '/');
        string streamingUrl = GetStreamingAssetsPathWithVersion(relativePath);

        using (UnityWebRequest www = UnityWebRequest.Get(streamingUrl))
        {
            yield return www.SendWebRequest();
            if (www.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError($"[StageAssetBundleManager] Bundle load failed (CDN + StreamingAssets): {bundleKey}, {www.error}");
                onComplete?.Invoke(false);
                yield break;
            }

            byte[] bundleData = www.downloadHandler.data;
            if (bundleData == null || bundleData.Length == 0)
            {
                Debug.LogError($"[StageAssetBundleManager] StreamingAssets empty: {bundleKey}");
                onComplete?.Invoke(false);
                yield break;
            }

            string header = System.Text.Encoding.ASCII.GetString(bundleData, 0, Math.Min(20, bundleData.Length)).ToLowerInvariant();
            if (header.StartsWith("<!doctype") || header.StartsWith("<html") || header.StartsWith("<?xml"))
            {
                Debug.LogError($"[StageAssetBundleManager] StreamingAssets returned HTML: {bundleKey}");
                onComplete?.Invoke(false);
                yield break;
            }

            AssetBundleCreateRequest request = AssetBundle.LoadFromMemoryAsync(bundleData);
            yield return request;
            if (request.assetBundle == null)
            {
                Debug.LogError($"[StageAssetBundleManager] AssetBundle create failed: {bundleKey}");
                onComplete?.Invoke(false);
                yield break;
            }

            loadedStageBundles[bundleKey] = request.assetBundle;
            onComplete?.Invoke(true);
        }
#else
        yield return AssetBundleCDNLoader.LoadBundleAsync(
            bundleKey,
            (name, bundle) =>
            {
                loadedBundle = bundle;
                loadSuccess = true;
            },
            (name, error) => { });

        if (!loadSuccess)
        {
            string cdnUrl = $"{cdnBaseUrl}/Theme{themeNumber}/{bundleKey}";
            bool downloadComplete = false;
            bool downloadSuccess = false;

            AssetBundleCDNLoader.DownloadBundle(
                cdnUrl,
                bundleKey,
                (name, fileSize) =>
                {
                    downloadSuccess = true;
                    downloadComplete = true;
                },
                (name, error) =>
                {
                    Debug.LogError($"[StageAssetBundleManager] CDN download failed: {bundleKey}, error: {error}");
                    downloadComplete = true;
                });

            while (!downloadComplete)
                yield return null;

            if (downloadSuccess)
            {
                loadSuccess = false;
                loadedBundle = null;
                yield return AssetBundleCDNLoader.LoadBundleAsync(
                    bundleKey,
                    (name, bundle) =>
                    {
                        loadedBundle = bundle;
                        loadSuccess = true;
                    },
                    (name, error) =>
                    {
                        Debug.LogError($"[StageAssetBundleManager] Memory load failed: {bundleKey}, error: {error}");
                    });
            }
        }

        if (loadSuccess && loadedBundle != null)
        {
            loadedStageBundles[bundleKey] = loadedBundle;
            onComplete?.Invoke(true);
            yield break;
        }

        Debug.LogWarning($"[StageAssetBundleManager] CDN load failed, fallback to StreamingAssets: {bundleKey}");
        string bundlePath = System.IO.Path.Combine(Application.streamingAssetsPath, "AssetBundles", $"Theme{themeNumber}", bundleKey);
        if (!System.IO.File.Exists(bundlePath))
        {
            Debug.LogError($"[StageAssetBundleManager] Bundle load failed (CDN + StreamingAssets): {bundleKey}");
            onComplete?.Invoke(false);
            yield break;
        }

        AssetBundleCreateRequest fileRequest = AssetBundle.LoadFromFileAsync(bundlePath);
        yield return fileRequest;
        if (fileRequest.assetBundle == null)
        {
            Debug.LogError($"[StageAssetBundleManager] Bundle load failed (CDN + StreamingAssets): {bundleKey}");
            onComplete?.Invoke(false);
            yield break;
        }

        loadedStageBundles[bundleKey] = fileRequest.assetBundle;
        onComplete?.Invoke(true);
#endif
    }

    
    /// <summary>
    /// 테마 스테이지 리스트 번들 가져오기 (LobbyManager에서 사용)
    /// </summary>
    public AssetBundle GetThemeStageListBundle(int themeNumber)
    {
        string bundleKey = $"theme{themeNumber}_stagelist";
        if (loadedStageBundles.ContainsKey(bundleKey))
        {
            return loadedStageBundles[bundleKey];
        }
        return null;
    }

    /// <summary>
    /// 테마 스테이지 리스트 번들 언로드
    /// </summary>
    public void UnloadThemeStageListBundle(int themeNumber, bool unloadAllLoadedObjects = false)
    {
        string bundleKey = $"theme{themeNumber}_stagelist";

        if (loadedStageBundles.ContainsKey(bundleKey))
        {
            AssetBundle bundle = loadedStageBundles[bundleKey];
            if (bundle != null)
            {
                bundle.Unload(unloadAllLoadedObjects);
            }
            loadedStageBundles.Remove(bundleKey);
        }
    }

    /// <summary>
    /// 지정한 테마 집합을 제외한 모든 테마 스테이지 리스트 번들 언로드 (LRU 관리용)
    /// </summary>
    public void UnloadThemeStageListBundlesExcept(ICollection<int> keepThemeNumbers, bool unloadAllLoadedObjects = false)
    {
        HashSet<int> keepSet = new HashSet<int>();
        if (keepThemeNumbers != null)
        {
            foreach (int theme in keepThemeNumbers)
            {
                keepSet.Add(theme);
            }
        }

        List<string> keysToUnload = new List<string>();
        foreach (string key in loadedStageBundles.Keys)
        {
            if (!IsThemeStageListBundleKey(key, out int themeNumber))
            {
                continue;
            }

            if (!keepSet.Contains(themeNumber))
            {
                keysToUnload.Add(key);
            }
        }

        foreach (string key in keysToUnload)
        {
            AssetBundle bundle = loadedStageBundles[key];
            if (bundle != null)
            {
                bundle.Unload(unloadAllLoadedObjects);
            }
            loadedStageBundles.Remove(key);
        }
    }

    private bool IsThemeStageListBundleKey(string bundleKey, out int themeNumber)
    {
        themeNumber = 0;
        if (string.IsNullOrEmpty(bundleKey))
        {
            return false;
        }

        if (!bundleKey.StartsWith("theme", StringComparison.OrdinalIgnoreCase) ||
            !bundleKey.EndsWith("_stagelist", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string themeNumberText = bundleKey.Substring("theme".Length, bundleKey.Length - "theme".Length - "_stagelist".Length);
        return int.TryParse(themeNumberText, out themeNumber);
    }
    
    /// <summary>
    /// 스테이지 번들 언로드
    /// </summary>
    public void UnloadStageBundle(int themeNumber, int stageNumber, bool unloadAllLoadedObjects = false)
    {
        string bundleKey = $"theme{themeNumber}_stage{stageNumber}";
        
        if (loadedStageBundles.ContainsKey(bundleKey))
        {
            AssetBundle bundle = loadedStageBundles[bundleKey];
            if (bundle != null)
            {
                bundle.Unload(unloadAllLoadedObjects);
            }
            loadedStageBundles.Remove(bundleKey);
        }
    }
    
    /// <summary>
    /// 모든 스테이지 번들 언로드
    /// </summary>
    public void UnloadAllStageBundles(bool unloadAllLoadedObjects = false)
    {
        foreach (var kvp in loadedStageBundles)
        {
            if (kvp.Value != null)
            {
                kvp.Value.Unload(unloadAllLoadedObjects);
            }
        }
        loadedStageBundles.Clear();
    }
    
    void OnDestroy()
    {
        UnloadAllStageBundles(true);
    }
}


