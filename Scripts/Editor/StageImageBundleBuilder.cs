using UnityEngine;
using UnityEditor;
using System.IO;
using System.Collections.Generic;

/// <summary>
/// 스테이지별 이미지 에셋번들 빌더
/// 각 테마의 스테이지별로 이미지 번들을 생성합니다.
/// 번들 이름: theme{themeNumber}_stage{stageNumber}
/// </summary>
public class StageImageBundleBuilder : EditorWindow
{
    private string resourcesPath = "Assets/Resources/Stages";
    private string outputPath = "StreamingAssets/AssetBundles";
    private BuildTarget buildTarget = BuildTarget.WebGL;
    private bool clearCache = true;
    private bool compressBundles = true;
    
    // 테마/스테이지 선택
    private int selectedThemeNumber = 1;
    private bool buildAllStagesInTheme = true; // 테마의 모든 스테이지 빌드
    private bool buildSpecificStage = false; // 특정 스테이지만 빌드
    private int selectedStageNumber = 1;
    
    private Vector2 scrollPosition;
    private List<string> buildLog = new List<string>();

    [MenuItem("Tools/Stage Image Bundle Builder", false, 60)]
    public static void ShowWindow()
    {
        GetWindow<StageImageBundleBuilder>("Stage Image Bundle Builder");
    }

    void OnGUI()
    {
        GUILayout.Label("스테이지별 이미지 에셋번들 빌드", EditorStyles.boldLabel);
        EditorGUILayout.Space();

        resourcesPath = EditorGUILayout.TextField("Resources 경로:", resourcesPath);
        outputPath = EditorGUILayout.TextField("출력 경로:", outputPath);
        buildTarget = (BuildTarget)EditorGUILayout.EnumPopup("빌드 타겟:", buildTarget);
        clearCache = EditorGUILayout.Toggle("빌드 전 캐시 클리어:", clearCache);
        compressBundles = EditorGUILayout.Toggle("번들 압축:", compressBundles);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("빌드 옵션", EditorStyles.boldLabel);
        
        selectedThemeNumber = EditorGUILayout.IntField("테마 번호:", selectedThemeNumber);
        if (selectedThemeNumber < 1) selectedThemeNumber = 1;
        
        buildAllStagesInTheme = EditorGUILayout.Toggle("테마의 모든 스테이지 빌드", buildAllStagesInTheme);
        
        if (buildAllStagesInTheme)
        {
            buildSpecificStage = false;
        }
        else
        {
            buildSpecificStage = EditorGUILayout.Toggle("특정 스테이지만 빌드", buildSpecificStage);
            if (buildSpecificStage)
            {
                selectedStageNumber = EditorGUILayout.IntField("스테이지 번호:", selectedStageNumber);
                if (selectedStageNumber < 1) selectedStageNumber = 1;
            }
        }

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox(
            "테마별 스테이지 이미지를 스테이지별로 번들로 빌드합니다.\n" +
            "각 스테이지는 별도의 번들로 생성됩니다.\n\n" +
            "번들 이름 형식: theme1_stage1, theme1_stage2 등\n" +
            "경로 형식: Resources/Stages/Theme{번호}/Stage{번호}/Question{번호}/",
            MessageType.Info
        );

        if (GUILayout.Button("에셋번들 빌드 시작", GUILayout.Height(30)))
        {
            BuildStageImageBundles();
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("빌드 로그:", EditorStyles.boldLabel);
        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition, GUILayout.Height(200));
        foreach (string log in buildLog)
        {
            EditorGUILayout.LabelField(log, EditorStyles.wordWrappedLabel);
        }
        EditorGUILayout.EndScrollView();
    }

    private void BuildStageImageBundles()
    {
        buildLog.Clear();
        AddLog("=== 스테이지별 이미지 번들 빌드 시작 ===");

        if (buildAllStagesInTheme)
        {
            AddLog($"빌드 모드: 테마 {selectedThemeNumber}의 모든 스테이지");
        }
        else if (buildSpecificStage)
        {
            AddLog($"빌드 모드: 테마 {selectedThemeNumber}의 스테이지 {selectedStageNumber}만");
        }

        string fullResourcesPath = Path.Combine(Application.dataPath, resourcesPath.Replace("Assets/", ""));
        if (!Directory.Exists(fullResourcesPath))
        {
            AddLog($"오류: Resources 경로를 찾을 수 없습니다: {fullResourcesPath}");
            EditorUtility.DisplayDialog("오류", "Resources 경로를 찾을 수 없습니다!", "확인");
            return;
        }

        // 테마별 폴더 구조: StreamingAssets/AssetBundles/Theme1/
        string fullOutputPath = Path.Combine(Application.dataPath, outputPath, $"Theme{selectedThemeNumber}");
        if (!Directory.Exists(fullOutputPath))
        {
            Directory.CreateDirectory(fullOutputPath);
            AddLog($"출력 디렉토리 생성: {fullOutputPath}");
        }

        // StreamingAssets 폴더가 없으면 생성
        string streamingAssetsPath = Path.Combine(Application.dataPath, "StreamingAssets");
        if (!Directory.Exists(streamingAssetsPath))
        {
            Directory.CreateDirectory(streamingAssetsPath);
            AddLog($"StreamingAssets 폴더 생성: {streamingAssetsPath}");
        }

        if (clearCache)
        {
            Caching.ClearCache();
            AddLog("캐시 클리어 완료");
        }

        // 선택된 테마 폴더 찾기
        string targetThemeDir = Path.Combine(fullResourcesPath, $"Theme{selectedThemeNumber}");
        if (!Directory.Exists(targetThemeDir))
        {
            AddLog($"오류: 테마 {selectedThemeNumber}를 찾을 수 없습니다: {targetThemeDir}");
            EditorUtility.DisplayDialog("오류", $"테마 {selectedThemeNumber}를 찾을 수 없습니다!", "확인");
            return;
        }

        AddLog($"\n선택된 테마: {selectedThemeNumber}");

        // Stage 폴더들 찾기
        string[] stageDirs = Directory.GetDirectories(targetThemeDir, "Stage*");
        AddLog($"테마 {selectedThemeNumber}: {stageDirs.Length}개 스테이지 발견");

        List<AssetBundleBuild> builds = new List<AssetBundleBuild>();

        foreach (string stageDir in stageDirs)
        {
            string stageName = Path.GetFileName(stageDir);
            int stageNumber = ExtractStageNumber(stageName);
            if (stageNumber <= 0) continue;

            // 특정 스테이지만 빌드하는 경우 필터링
            if (buildSpecificStage && stageNumber != selectedStageNumber)
            {
                continue;
            }

            // 스테이지 폴더 내의 모든 에셋 파일 찾기 (재귀적으로)
            List<string> assetPaths = new List<string>();

            // Stage 폴더 내의 모든 파일을 재귀적으로 검색
            string[] allFiles = Directory.GetFiles(stageDir, "*", SearchOption.AllDirectories);

            foreach (string filePath in allFiles)
            {
                // 메타 파일 제외
                if (filePath.EndsWith(".meta")) continue;
                
                // Unity 에셋으로 인식되는 파일만 포함
                string extension = Path.GetExtension(filePath).ToLower();
                
                // Unity가 인식하는 에셋 확장자들
                string[] validExtensions = { 
                    ".png", ".jpg", ".jpeg", ".tga", ".psd", // 이미지
                    ".prefab", // 프리팹
                    ".mat", // 머티리얼
                    ".asset", // 에셋
                    ".json", // JSON 데이터 파일
                    ".fbx", ".obj", ".dae", ".3ds", ".dxf", ".blend", ".max", // 모델
                    ".anim", ".controller", // 애니메이션
                    ".shader", ".compute", // 셰이더
                    ".mp3", ".wav", ".ogg", ".aiff", // 오디오
                    ".mp4", ".mov", ".avi", // 비디오
                };
                
                bool isValidAsset = false;
                foreach (string validExt in validExtensions)
                {
                    if (extension == validExt)
                    {
                        isValidAsset = true;
                        break;
                    }
                }
                
                if (isValidAsset)
                {
                    // Assets 경로로 변환
                    string relativePath = "Assets" + filePath.Replace(Application.dataPath, "").Replace('\\', '/');
                    
                    // 파일이 실제로 존재하는지 확인
                    if (File.Exists(filePath))
                    {
                        assetPaths.Add(relativePath);
                    }
                }
            }

            if (assetPaths.Count > 0)
            {
                AssetBundleBuild build = new AssetBundleBuild();
                build.assetBundleName = $"theme{selectedThemeNumber}_stage{stageNumber}";
                build.assetNames = assetPaths.ToArray();
                builds.Add(build);

                AddLog($"  {stageName} → theme{selectedThemeNumber}_stage{stageNumber} ({assetPaths.Count}개 에셋)");
            }

        }

        if (builds.Count == 0)
        {
            string errorMessage = "빌드할 스테이지가 없습니다!";
            if (buildSpecificStage)
            {
                errorMessage = $"테마 {selectedThemeNumber}의 스테이지 {selectedStageNumber}를 찾을 수 없습니다!";
            }
            else
            {
                errorMessage = $"테마 {selectedThemeNumber}에 빌드할 스테이지가 없습니다!";
            }

            AddLog($"오류: {errorMessage}");
            EditorUtility.DisplayDialog("오류",
                $"{errorMessage}\n\n" +
                $"Resources 경로: {fullResourcesPath}\n" +
                $"경로 형식: Resources/Stages/Theme{selectedThemeNumber}/Stage{{번호}}/Question{{번호}}/ 등\n\n" +
                $"해당 경로에 이미지를 준비해주세요.",
                "확인");
            return;
        }

        BuildAssetBundleOptions options = BuildAssetBundleOptions.None;
        if (compressBundles)
        {
            options |= BuildAssetBundleOptions.ChunkBasedCompression;
            AddLog("\n압축: LZ4 (ChunkBasedCompression)");
        }
        else
        {
            options |= BuildAssetBundleOptions.UncompressedAssetBundle;
            AddLog("\n압축: 없음");
        }

        AddLog($"\n빌드 시작: {builds.Count}개 번들, 타겟: {buildTarget}");
        BuildPipeline.BuildAssetBundles(fullOutputPath, builds.ToArray(), options, buildTarget);

        AddLog("\n=== 빌드 완료 ===");
        AddLog($"출력 경로: {fullOutputPath}");

        // 빌드 결과 확인
        foreach (var build in builds)
        {
            string bundlePath = Path.Combine(fullOutputPath, build.assetBundleName);
            if (File.Exists(bundlePath))
            {
                FileInfo fileInfo = new FileInfo(bundlePath);
                AddLog($"  {build.assetBundleName}: {fileInfo.Length / 1024f / 1024f:F2} MB");
            }
        }

        AssetDatabase.Refresh();
        EditorUtility.DisplayDialog("완료", $"에셋번들 빌드 완료!\n{builds.Count}개 번들 생성", "확인");

    }

    private int ExtractThemeNumber(string themeName)
    {
        // "Theme1" -> 1
        string numberStr = themeName.Replace("Theme", "");
        return int.TryParse(numberStr, out int number) ? number : 0;
    }

    private int ExtractStageNumber(string stageName)
    {
        // "Stage1" -> 1
        string numberStr = stageName.Replace("Stage", "");
        return int.TryParse(numberStr, out int number) ? number : 0;
    }

    private void AddLog(string message)
    {
        buildLog.Add($"[{System.DateTime.Now:HH:mm:ss}] {message}");
        Debug.Log($"[StageImageBundleBuilder] {message}");
    }

}

