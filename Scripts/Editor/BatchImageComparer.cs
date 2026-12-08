using UnityEngine;
using UnityEditor;
using System.IO;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Resources/CompareImage 폴더의 이미지를 일괄 비교하는 에디터 도구
/// </summary>
public class BatchImageComparer : EditorWindow
{
    private float threshold = 0.1f;
    private int blockSize = 20;
    private int minBlockCount = 3;

    //private string compareImagePath = "Assets/Resources/CompareImage";
    private List<string> imageFiles = new List<string>();
    private Vector2 scrollPosition;

    [MenuItem("Tools/일괄 이미지 비교", false, 10)]
    public static void ShowWindow()
    {
        GetWindow<BatchImageComparer>("일괄 이미지 비교");
    }

    void OnGUI()
    {
        GUILayout.Label("일괄 이미지 비교 도구", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Resources/CompareImage 폴더의 이미지를 비교합니다.\n" +
            "짝수 번호(0,2,4...) = origin, 홀수 번호(1,3,5...) = diff\n" +
            "차이점이 정확히 2개인 것만 저장됩니다.",
            MessageType.Info
        );
        GUILayout.Space(10);

        // 저장 위치 안내
        EditorGUILayout.HelpBox(
            "저장 위치: Resources/CompareImage/SuccessCompare/Question{번호}/",
            MessageType.Info
        );

        GUILayout.Space(10);

        // 비교 설정
        EditorGUILayout.LabelField("비교 설정", EditorStyles.boldLabel);
        threshold = EditorGUILayout.Slider("차이 감지 임계값", threshold, 0.05f, 0.5f);
        blockSize = EditorGUILayout.IntSlider("블록 크기 (픽셀)", blockSize, 15, 60);
        minBlockCount = EditorGUILayout.IntField("최소 차이점 블록 개수", minBlockCount);

        GUILayout.Space(20);

        // 이미지 파일 목록 표시
        EditorGUILayout.LabelField("이미지 파일 목록", EditorStyles.boldLabel);
        
        if (GUILayout.Button("이미지 파일 스캔", GUILayout.Height(30)))
        {
            ScanImageFiles();
        }

        GUILayout.Space(10);

        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition, GUILayout.Height(200));
        if (imageFiles.Count > 0)
        {
            EditorGUILayout.LabelField($"발견된 이미지: {imageFiles.Count}개");
            foreach (var file in imageFiles)
            {
                EditorGUILayout.LabelField(Path.GetFileName(file));
            }
        }
        else
        {
            EditorGUILayout.HelpBox("이미지 파일을 스캔해주세요.", MessageType.Info);
        }
        EditorGUILayout.EndScrollView();

        GUILayout.Space(20);

        // 일괄 비교 버튼
        GUI.enabled = imageFiles.Count >= 2;
        if (GUILayout.Button("일괄 비교 및 저장", GUILayout.Height(40)))
        {
            CompareAndSaveAll();
        }
        GUI.enabled = true;
    }

    /// <summary>
    /// CompareImage 폴더에서 이미지 파일 스캔
    /// </summary>
    private void ScanImageFiles()
    {
        imageFiles.Clear();

        string folderPath = Path.Combine(Application.dataPath, "Resources", "CompareImage");
        
        if (!Directory.Exists(folderPath))
        {
            EditorUtility.DisplayDialog(
                "오류",
                $"폴더를 찾을 수 없습니다:\n{folderPath}",
                "확인"
            );
            return;
        }

        // 이미지 파일 찾기 (jpg, jpeg, png)
        string[] extensions = { "*.jpg", "*.jpeg", "*.png" };
        foreach (string extension in extensions)
        {
            string[] files = Directory.GetFiles(folderPath, extension, SearchOption.TopDirectoryOnly);
            imageFiles.AddRange(files);
        }

        // 파일명의 숫자로 정렬
        imageFiles = imageFiles.OrderBy(file =>
        {
            string fileName = Path.GetFileNameWithoutExtension(file);
            if (int.TryParse(fileName, out int number))
            {
                return number;
            }
            return int.MaxValue; // 숫자가 아니면 맨 뒤로
        }).ToList();

        Debug.Log($"이미지 파일 {imageFiles.Count}개 발견");
    }

    /// <summary>
    /// 모든 이미지 비교 및 저장
    /// </summary>
    private void CompareAndSaveAll()
    {
        if (imageFiles.Count < 2)
        {
            EditorUtility.DisplayDialog("오류", "비교할 이미지가 2개 이상 필요합니다!", "확인");
            return;
        }

        // 기존 SuccessCompare 폴더의 모든 내용 삭제
        string successComparePath = Path.Combine(Application.dataPath, "Resources", "CompareImage", "SuccessCompare");
        if (Directory.Exists(successComparePath))
        {
            try
            {
                Directory.Delete(successComparePath, true);
                Debug.Log($"기존 SuccessCompare 폴더 삭제 완료: {successComparePath}");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"SuccessCompare 폴더 삭제 실패: {e.Message}");
            }
        }

        // 기존 FailCompareImage 폴더의 모든 내용 삭제
        string failComparePath = Path.Combine(Application.dataPath, "Resources", "CompareImage", "FailCompareImage");
        if (Directory.Exists(failComparePath))
        {
            try
            {
                Directory.Delete(failComparePath, true);
                Debug.Log($"기존 FailCompareImage 폴더 삭제 완료: {failComparePath}");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"FailCompareImage 폴더 삭제 실패: {e.Message}");
            }
        }

        // 폴더 삭제 후 AssetDatabase 새로고침
        AssetDatabase.Refresh();
        System.Threading.Thread.Sleep(100);

        int successCount = 0;
        int failCount = 0;
        int questionNumber = 1;
        List<string> failedPairs = new List<string>();

        // 짝수 개수 확인 (origin과 diff가 쌍을 이루어야 함)
        int pairCount = imageFiles.Count / 2;

        for (int i = 0; i < pairCount; i++)
        {
            int originIndex = i * 2;
            int diffIndex = i * 2 + 1;

            if (originIndex >= imageFiles.Count || diffIndex >= imageFiles.Count)
            {
                break;
            }

            string originFile = imageFiles[originIndex];
            string diffFile = imageFiles[diffIndex];

            string originName = Path.GetFileNameWithoutExtension(originFile);
            string diffName = Path.GetFileNameWithoutExtension(diffFile);

            // 진행률 표시
            float progress = (float)i / pairCount;
            EditorUtility.DisplayProgressBar(
                "일괄 비교 진행 중",
                $"처리 중: {originName} vs {diffName} ({i + 1}/{pairCount})",
                progress
            );

            // 이미지 로드 및 텍스처 설정
            if (ProcessImagePair(originFile, diffFile, questionNumber))
            {
                successCount++;
                questionNumber++;
            }
            else
            {
                failCount++;
                failedPairs.Add($"{originName} vs {diffName}");
                // 실패한 이미지 쌍을 FailCompareImage 폴더에 저장
                SaveFailedImagePair(originFile, diffFile, i + 1);
            }
        }

        EditorUtility.ClearProgressBar();

        // 결과 표시
        string resultMessage = $"처리 완료!\n\n";
        resultMessage += $"성공: {successCount}개\n";
        resultMessage += $"실패: {failCount}개";

        if (failedPairs.Count > 0)
        {
            resultMessage += "\n\n실패한 쌍:\n";
            resultMessage += string.Join("\n", failedPairs);
        }

        EditorUtility.DisplayDialog("일괄 비교 완료", resultMessage, "확인");
    }

    /// <summary>
    /// 이미지 쌍 처리 (텍스처 설정, 비교, 저장)
    /// </summary>
    private bool ProcessImagePair(string originFilePath, string diffFilePath, int qNum)
    {
        // Assets 경로로 변환 (CompareImage의 원본 이미지)
        string originAssetPath = "Assets" + originFilePath.Replace(Application.dataPath, "").Replace('\\', '/');
        string diffAssetPath = "Assets" + diffFilePath.Replace(Application.dataPath, "").Replace('\\', '/');

        // CompareImage의 원본 이미지 텍스처 임포트 설정 자동 변경 (비교를 위해 필요)
        bool originSetup = SetupTextureImportSettingsForAsset(originAssetPath);
        bool diffSetup = SetupTextureImportSettingsForAsset(diffAssetPath);

        if (!originSetup || !diffSetup)
        {
            Debug.LogWarning($"텍스처 설정 변경 실패: {originAssetPath} 또는 {diffAssetPath}");
        }

        // 재임포트 완료 대기
        AssetDatabase.Refresh();
        AssetDatabase.ImportAsset(originAssetPath, ImportAssetOptions.ForceUpdate);
        AssetDatabase.ImportAsset(diffAssetPath, ImportAssetOptions.ForceUpdate);
        System.Threading.Thread.Sleep(300);

        // 이미지 로드
        Texture2D originTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(originAssetPath);
        Texture2D diffTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(diffAssetPath);

        if (originTexture == null || diffTexture == null)
        {
            Debug.LogWarning($"이미지를 로드할 수 없습니다: {originAssetPath} 또는 {diffAssetPath}");
            return false;
        }

        // 텍스처 읽기 가능한지 확인
        if (!originTexture.isReadable || !diffTexture.isReadable)
        {
            Debug.LogWarning($"텍스처가 읽기 가능하지 않습니다: {originAssetPath} 또는 {diffAssetPath}");
            return false;
        }

        // Sprite로 변환
        Sprite originSprite = Sprite.Create(
            originTexture,
            new Rect(0, 0, originTexture.width, originTexture.height),
            new Vector2(0.5f, 0.5f)
        );

        Sprite diffSprite = Sprite.Create(
            diffTexture,
            new Rect(0, 0, diffTexture.width, diffTexture.height),
            new Vector2(0.5f, 0.5f)
        );

        // 차이점 찾기
        List<DifferencePoint> differences = ImageComparer.FindDifferences(
            originSprite,
            diffSprite,
            threshold,
            blockSize,
            minBlockCount
        );

        // 차이점이 정확히 2개가 아니면 실패
        if (differences.Count != 2)
        {
            Debug.LogWarning($"차이점이 2개가 아닙니다: {differences.Count}개");
            return false;
        }

        // 저장 폴더 생성 (CompareImage/SuccessCompare/Question{번호})
        string saveFolderPath = Path.Combine(
            Application.dataPath,
            "Resources",
            "CompareImage",
            "SuccessCompare",
            $"Question{qNum}"
        );

        if (!Directory.Exists(saveFolderPath))
        {
            Directory.CreateDirectory(saveFolderPath);
        }

        // 이미지 복사 (짝수는 origin, 홀수는 diff로 이름 변경)
        string originExtension = Path.GetExtension(originFilePath).ToLower();
        string diffExtension = Path.GetExtension(diffFilePath).ToLower();
        
        // 확장자가 없으면 기본값으로 jpg 사용
        if (string.IsNullOrEmpty(originExtension))
        {
            originExtension = ".jpg";
        }
        if (string.IsNullOrEmpty(diffExtension))
        {
            diffExtension = ".jpg";
        }

        string originDestPath = Path.Combine(saveFolderPath, "origin" + originExtension);
        string diffDestPath = Path.Combine(saveFolderPath, "diff" + diffExtension);

        // 기존 파일이 있으면 삭제
        if (File.Exists(originDestPath))
        {
            File.Delete(originDestPath);
        }
        if (File.Exists(diffDestPath))
        {
            File.Delete(diffDestPath);
        }

        File.Copy(originFilePath, originDestPath, true);
        File.Copy(diffFilePath, diffDestPath, true);

        // 파일 복사 후 AssetDatabase에 등록
        AssetDatabase.Refresh();
        System.Threading.Thread.Sleep(100); // 파일 시스템 반영 대기

        // 복사된 파일의 Assets 경로
        string originDestAssetPath = "Assets" + originDestPath.Replace(Application.dataPath, "").Replace('\\', '/');
        string diffDestAssetPath = "Assets" + diffDestPath.Replace(Application.dataPath, "").Replace('\\', '/');

        // 원본 이미지의 텍스처 설정을 복사된 파일에 적용
        // (originAssetPath와 diffAssetPath는 이미 227-228줄에서 정의됨)
        CopyTextureImportSettings(originAssetPath, originDestAssetPath);
        CopyTextureImportSettings(diffAssetPath, diffDestAssetPath);

        // 복사된 파일의 텍스처 임포트 설정 자동 변경 (확실하게 적용)
        bool originDestSetup = SetupTextureImportSettingsForAsset(originDestAssetPath);
        bool diffDestSetup = SetupTextureImportSettingsForAsset(diffDestAssetPath);

        if (!originDestSetup || !diffDestSetup)
        {
            Debug.LogWarning($"복사된 이미지의 텍스처 설정 변경 실패: {originDestAssetPath} 또는 {diffDestAssetPath}");
        }

        // 재임포트 완료 대기
        AssetDatabase.Refresh();
        AssetDatabase.ImportAsset(originDestAssetPath, ImportAssetOptions.ForceUpdate);
        AssetDatabase.ImportAsset(diffDestAssetPath, ImportAssetOptions.ForceUpdate);
        System.Threading.Thread.Sleep(300);

        // JSON 저장 (SuccessCompare 폴더에 저장)
        QuestionData data = new QuestionData
        {
            questionNumber = qNum,
            totalDifferences = differences.Count,
            differences = differences
        };

        // JSON 파일 저장 경로
        string jsonFolderPath = saveFolderPath;
        string jsonFilePath = Path.Combine(jsonFolderPath, "data.json");
        string json = JsonUtility.ToJson(data, true);
        
        File.WriteAllText(jsonFilePath, json);
        Debug.Log($"JSON 파일 저장 완료: {jsonFilePath}");

        AssetDatabase.Refresh();

        return true;
    }

    /// <summary>
    /// 실패한 이미지 쌍을 FailCompareImage 폴더에 저장
    /// </summary>
    private void SaveFailedImagePair(string originFilePath, string diffFilePath, int pairNumber)
    {
        // 저장 폴더 생성 (CompareImage/FailCompareImage/Pair{번호})
        string saveFolderPath = Path.Combine(
            Application.dataPath,
            "Resources",
            "CompareImage",
            "FailCompareImage",
            $"Pair{pairNumber}"
        );

        if (!Directory.Exists(saveFolderPath))
        {
            Directory.CreateDirectory(saveFolderPath);
        }

        // 이미지 복사
        string originExtension = Path.GetExtension(originFilePath).ToLower();
        string diffExtension = Path.GetExtension(diffFilePath).ToLower();
        
        // 확장자가 없으면 기본값으로 jpg 사용
        if (string.IsNullOrEmpty(originExtension))
        {
            originExtension = ".jpg";
        }
        if (string.IsNullOrEmpty(diffExtension))
        {
            diffExtension = ".jpg";
        }

        string originDestPath = Path.Combine(saveFolderPath, "origin" + originExtension);
        string diffDestPath = Path.Combine(saveFolderPath, "diff" + diffExtension);

        // 기존 파일이 있으면 삭제
        if (File.Exists(originDestPath))
        {
            File.Delete(originDestPath);
        }
        if (File.Exists(diffDestPath))
        {
            File.Delete(diffDestPath);
        }

        File.Copy(originFilePath, originDestPath, true);
        File.Copy(diffFilePath, diffDestPath, true);

        // 파일 복사 후 AssetDatabase에 등록
        AssetDatabase.Refresh();
        System.Threading.Thread.Sleep(100); // 파일 시스템 반영 대기

        // 복사된 파일의 Assets 경로
        string originDestAssetPath = "Assets" + originDestPath.Replace(Application.dataPath, "").Replace('\\', '/');
        string diffDestAssetPath = "Assets" + diffDestPath.Replace(Application.dataPath, "").Replace('\\', '/');

        // 원본 이미지의 텍스처 설정을 복사된 파일에 적용
        string originAssetPath = "Assets" + originFilePath.Replace(Application.dataPath, "").Replace('\\', '/');
        string diffAssetPath = "Assets" + diffFilePath.Replace(Application.dataPath, "").Replace('\\', '/');
        
        CopyTextureImportSettings(originAssetPath, originDestAssetPath);
        CopyTextureImportSettings(diffAssetPath, diffDestAssetPath);

        // 복사된 파일의 텍스처 임포트 설정 자동 변경
        SetupTextureImportSettingsForAsset(originDestAssetPath);
        SetupTextureImportSettingsForAsset(diffDestAssetPath);

        // 재임포트 완료 대기
        AssetDatabase.Refresh();
        AssetDatabase.ImportAsset(originDestAssetPath, ImportAssetOptions.ForceUpdate);
        AssetDatabase.ImportAsset(diffDestAssetPath, ImportAssetOptions.ForceUpdate);
        System.Threading.Thread.Sleep(300);

        Debug.Log($"실패한 이미지 쌍 저장 완료: Pair{pairNumber}");
    }

    /// <summary>
    /// 텍스처 임포트 설정을 자동으로 변경 (Assets 경로 직접 사용)
    /// </summary>
    private bool SetupTextureImportSettingsForAsset(string assetPath)
    {
        if (string.IsNullOrEmpty(assetPath) || !assetPath.StartsWith("Assets/"))
        {
            return false;
        }

        // 파일이 존재하는지 확인
        if (!File.Exists(assetPath))
        {
            return false;
        }

        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer == null)
        {
            return false;
        }

        bool needsUpdate = false;

        if (importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            needsUpdate = true;
        }

        if (importer.spriteImportMode != SpriteImportMode.Single)
        {
            importer.spriteImportMode = SpriteImportMode.Single;
            needsUpdate = true;
        }

        if (!importer.isReadable)
        {
            importer.isReadable = true;
            needsUpdate = true;
        }

        if (needsUpdate)
        {
            // 설정 저장 및 재임포트
            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();
            
            // 재임포트 완료 대기
            AssetDatabase.Refresh();
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            
            Debug.Log($"텍스처 설정 자동 변경 완료: {assetPath}");
        }

        return true;
    }

    /// <summary>
    /// 원본 이미지의 텍스처 임포트 설정을 복사된 파일에 적용
    /// </summary>
    private void CopyTextureImportSettings(string sourceAssetPath, string destAssetPath)
    {
        if (string.IsNullOrEmpty(sourceAssetPath) || string.IsNullOrEmpty(destAssetPath))
        {
            return;
        }

        TextureImporter sourceImporter = AssetImporter.GetAtPath(sourceAssetPath) as TextureImporter;
        TextureImporter destImporter = AssetImporter.GetAtPath(destAssetPath) as TextureImporter;

        if (sourceImporter == null || destImporter == null)
        {
            return;
        }

        bool needsUpdate = false;

        // 원본의 설정을 복사
        if (destImporter.textureType != sourceImporter.textureType)
        {
            destImporter.textureType = sourceImporter.textureType;
            needsUpdate = true;
        }

        if (destImporter.spriteImportMode != sourceImporter.spriteImportMode)
        {
            destImporter.spriteImportMode = sourceImporter.spriteImportMode;
            needsUpdate = true;
        }

        if (destImporter.isReadable != sourceImporter.isReadable)
        {
            destImporter.isReadable = sourceImporter.isReadable;
            needsUpdate = true;
        }

        // Sprite로 설정되어 있지 않으면 Sprite로 변경
        if (destImporter.textureType != TextureImporterType.Sprite)
        {
            destImporter.textureType = TextureImporterType.Sprite;
            needsUpdate = true;
        }

        if (destImporter.spriteImportMode != SpriteImportMode.Single)
        {
            destImporter.spriteImportMode = SpriteImportMode.Single;
            needsUpdate = true;
        }

        if (!destImporter.isReadable)
        {
            destImporter.isReadable = true;
            needsUpdate = true;
        }

        if (needsUpdate)
        {
            EditorUtility.SetDirty(destImporter);
            destImporter.SaveAndReimport();
            Debug.Log($"텍스처 설정 복사 완료: {destAssetPath}");
        }
    }
}

