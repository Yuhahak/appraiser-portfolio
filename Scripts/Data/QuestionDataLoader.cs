using UnityEngine;
using System.IO;    
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// 문제 데이터를 로드하는 매니저
/// 에디터: Resources 먼저 시도, 실패 시 AssetBundle 폴백
/// WebGL: AssetBundle만 시도
/// </summary>
public class QuestionDataLoader : MonoBehaviour
{
    // Resources.Load 캐싱
    private static Dictionary<string, TextAsset> textAssetCache = new Dictionary<string, TextAsset>();
    private static Dictionary<string, QuestionData> questionDataCache = new Dictionary<string, QuestionData>();
    
    /// <summary>
    /// JSON 파일에서 문제 데이터 로드 (테마별 경로)
    /// 에디터: Resources 먼저 시도, 실패 시 AssetBundle 폴백
    /// WebGL: AssetBundle만 시도
    /// </summary>
    public static QuestionData LoadQuestionData(int themeNumber, int stageNumber, int questionNumber)
    {
        #if UNITY_WEBGL && !UNITY_EDITOR
        // WebGL: AssetBundle만 시도
        return LoadQuestionDataFromAssetBundle(themeNumber, stageNumber, questionNumber);
        #else
        // 에디터/기타 플랫폼: Resources 먼저 시도, 실패 시 AssetBundle 폴백
        QuestionData data = LoadQuestionDataFromResources(themeNumber, stageNumber, questionNumber);
        
        if (data == null)
        {
            Debug.LogWarning($"[QuestionDataLoader] Resources 로드 실패, AssetBundle로 폴백: Theme{themeNumber}/Stage{stageNumber}/Question{questionNumber}");
            data = LoadQuestionDataFromAssetBundle(themeNumber, stageNumber, questionNumber);
        }
        
        return data;
        #endif
    }
    
    /// <summary>
    /// Resources에서 문제 데이터 로드
    /// </summary>
    private static QuestionData LoadQuestionDataFromResources(int themeNumber, int stageNumber, int questionNumber)
    {
        string path = $"Stages/Theme{themeNumber}/Stage{stageNumber}/Question{questionNumber}/data";
        string cacheKey = $"{themeNumber}_{stageNumber}_{questionNumber}";
        
        // 캐시 확인
        if (questionDataCache.ContainsKey(cacheKey))
        {
            return questionDataCache[cacheKey];
        }
        
        // Resources에서 JSON 텍스트 로드 (캐싱)
        TextAsset jsonFile = GetCachedTextAsset(path);
        
        if (jsonFile != null)
        {
            try
            {
                QuestionData data = JsonUtility.FromJson<QuestionData>(jsonFile.text);
                
                // 캐시에 저장
                questionDataCache[cacheKey] = data;
                return data;
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[QuestionDataLoader] JSON 파싱 오류: {e.Message}");
                return null;
            }
        }
        else
        {
            Debug.LogWarning($"[QuestionDataLoader] Resources에서 문제 데이터를 찾을 수 없습니다: {path}");
            return null;
        }
    }
    
    /// <summary>
    /// TextAsset 캐싱 및 반환
    /// </summary>
    private static TextAsset GetCachedTextAsset(string path)
    {
        if (string.IsNullOrEmpty(path))
            return null;
        
        if (!textAssetCache.ContainsKey(path))
        {
            TextAsset textAsset = Resources.Load<TextAsset>(path);
            if (textAsset != null)
            {
                textAssetCache[path] = textAsset;
            }
        }
        return textAssetCache.ContainsKey(path) ? textAssetCache[path] : null;
    }
    
    /// <summary>
    /// AssetBundle에서 문제 데이터 로드
    /// </summary>
    private static QuestionData LoadQuestionDataFromAssetBundle(int themeNumber, int stageNumber, int questionNumber)
    {
        if (StageAssetBundleManager.Instance == null)
        {
            Debug.LogError("[QuestionDataLoader] StageAssetBundleManager를 찾을 수 없습니다!");
            return null;
        }
        
        string bundleKey = $"theme{themeNumber}_stage{stageNumber}";
        
        // 번들이 로드되어 있는지 확인
        if (!StageAssetBundleManager.Instance.IsStageBundleLoaded(themeNumber, stageNumber))
        {
            Debug.LogWarning($"[QuestionDataLoader] 스테이지 번들이 로드되지 않았습니다: {bundleKey}");
            return null;
        }
        
        // AssetBundle에서 TextAsset 로드
        TextAsset jsonFile = StageAssetBundleManager.Instance.LoadTextAssetFromBundle(themeNumber, stageNumber, questionNumber);
        
        if (jsonFile != null)
        {
            try
            {
                QuestionData data = JsonUtility.FromJson<QuestionData>(jsonFile.text);
                return data;
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[QuestionDataLoader] JSON 파싱 오류: {e.Message}");
                return null;
            }
        }
        else
        {
            Debug.LogWarning($"[QuestionDataLoader] AssetBundle에서 문제 데이터를 찾을 수 없습니다: Theme{themeNumber}/Stage{stageNumber}/Question{questionNumber}");
            return null;
        }
    }
    
    /// <summary>
    /// JSON 파일에서 문제 데이터 로드 (기존 호환성 유지)
    /// </summary>
    public static QuestionData LoadQuestionData(int stageNumber, int questionNumber)
    {
        // 테마 정보가 없으면 기본 테마(1)로 로드
        return LoadQuestionData(1, stageNumber, questionNumber);
    }
    
    /// <summary>
    /// 문제 데이터를 JSON 파일로 저장 (에디터용, 테마별 경로)
    /// </summary>
    public static void SaveQuestionData(QuestionData data, int themeNumber, int stageNumber, int questionNumber)
    {
        string json = JsonUtility.ToJson(data, true);
        string folderPath = $"Assets/Resources/Stages/Theme{themeNumber}/Stage{stageNumber}/Question{questionNumber}";
        string filePath = $"{folderPath}/data.json";
        
        // 폴더가 없으면 생성
        if (!Directory.Exists(folderPath))
        {
            Directory.CreateDirectory(folderPath);
        }
        
        File.WriteAllText(filePath, json);
        
        #if UNITY_EDITOR
        UnityEditor.AssetDatabase.Refresh();
        #endif
    }

    /// <summary>
    /// 문제 데이터를 JSON 파일로 저장 (기존 호환성 유지)
    /// </summary>
    public static void SaveQuestionData(QuestionData data, int stageNumber, int questionNumber)
    {
        // 테마 정보가 없으면 기본 테마(1)로 저장
        SaveQuestionData(data, 1, stageNumber, questionNumber);
    }
}
