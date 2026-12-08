using UnityEngine;
using UnityEditor;
using System.IO;
using System.Collections.Generic;

/// <summary>
/// 이미지를 자동으로 비교하여 차이점을 찾고 JSON 파일을 생성하는 에디터 도구
/// </summary>
public class AutoDifferenceFinder : EditorWindow
{
    private int pairNumber = 1; // Pair 번호
    private float threshold = 0.1f; // 기본값 높임 (더 엄격하게)
    private int blockSize = 20; // 기본값 크게 (더 대략적으로)
    private int minBlockCount = 3; // 기본값 높임 (더 큰 그룹만 인정)
    
    private bool useManualInput = false; // 수동 입력 모드
    private Vector2 manualDifference1 = new Vector2(0.5f, 0.5f); // 첫 번째 차이점 (정규화 좌표)
    private Vector2 manualDifference2 = new Vector2(0.5f, 0.5f); // 두 번째 차이점 (정규화 좌표)
    private int selectedDifferenceIndex = 0; // 선택된 차이점 (0 또는 1)
    private Vector2 scrollPosition = Vector2.zero; // 스크롤 위치
    private float previewImageSize = 700f; // 미리보기 이미지 크기
    
    private enum PathType
    {
        FailCompareImage,  // CompareImage/FailCompareImage/Pair{번호}
        SuccessCompare     // CompareImage/SuccessCompare/Question{번호}
    }
    private PathType pathType = PathType.FailCompareImage; // 경로 타입
     
    [MenuItem("Tools/자동 차이점 찾기", false, 20)]
    public static void ShowWindow()
    {
        GetWindow<AutoDifferenceFinder>("자동 차이점 찾기");
    }

    void OnGUI()
    {
        GUILayout.Label("이미지 자동 비교 도구", EditorStyles.boldLabel);
        GUILayout.Space(10);

        // Pair 번호
        pairNumber = EditorGUILayout.IntField("Pair 번호", pairNumber);
        
        GUILayout.Space(10);

        // 경로 타입 선택
        EditorGUILayout.LabelField("저장 경로 선택:", EditorStyles.boldLabel);
        pathType = (PathType)EditorGUILayout.EnumPopup("경로 타입", pathType);
        
        GUILayout.Space(5);
        
        // 이미지 경로 표시 (선택한 경로 타입에 따라)
        string originalImagePath;
        string differenceImagePath;
        string jsonSavePath;
        
        if (pathType == PathType.FailCompareImage)
        {
            originalImagePath = $"CompareImage/FailCompareImage/Pair{pairNumber}/origin";
            differenceImagePath = $"CompareImage/FailCompareImage/Pair{pairNumber}/diff";
            jsonSavePath = $"Assets/Resources/CompareImage/FailCompareImage/Pair{pairNumber}/data.json";
        }
        else
        {
            originalImagePath = $"CompareImage/SuccessCompare/Question{pairNumber}/origin";
            differenceImagePath = $"CompareImage/SuccessCompare/Question{pairNumber}/diff";
            jsonSavePath = $"Assets/Resources/CompareImage/SuccessCompare/Question{pairNumber}/data.json";
        }
        
        EditorGUILayout.LabelField("원본 이미지 경로:", originalImagePath);
        EditorGUILayout.LabelField("차이 이미지 경로:", differenceImagePath);
        
        GUILayout.Space(10);
        
        // 이미지 존재 여부 확인
        Sprite originalSprite = Resources.Load<Sprite>(originalImagePath);
        Sprite differenceSprite = Resources.Load<Sprite>(differenceImagePath);
        
        if (originalSprite == null)
        {
            EditorGUILayout.HelpBox($"원본 이미지를 찾을 수 없습니다: {originalImagePath}", MessageType.Warning);
        }
        else
        {
            EditorGUILayout.HelpBox($"원본 이미지 찾음: {originalSprite.name}", MessageType.Info);
        }
        
        if (differenceSprite == null)
        {
            EditorGUILayout.HelpBox($"차이 이미지를 찾을 수 없습니다: {differenceImagePath}", MessageType.Warning);
        }
        else
        {
            EditorGUILayout.HelpBox($"차이 이미지 찾음: {differenceSprite.name}", MessageType.Info);
        }

        GUILayout.Space(10);

        // 모드 선택
        useManualInput = EditorGUILayout.Toggle("수동 입력 모드", useManualInput);
        
        GUILayout.Space(10);

        if (useManualInput)
        {
            // 수동 입력 모드
            EditorGUILayout.LabelField("수동 차이점 입력", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("이미지를 클릭하거나 슬라이더로 좌표를 입력하세요.\n정규화된 좌표 (0~1)를 사용합니다.", MessageType.Info);
            
            GUILayout.Space(5);
            
            // 차이점 선택
            EditorGUILayout.LabelField("설정할 차이점 선택:");
            selectedDifferenceIndex = EditorGUILayout.IntPopup("차이점", selectedDifferenceIndex, 
                new string[] { "첫 번째 차이점", "두 번째 차이점" }, new int[] { 0, 1 });
            
            GUILayout.Space(10);
            
            // 이미지 미리보기 및 클릭 처리
            if (originalSprite != null || differenceSprite != null)
            {
                EditorGUILayout.LabelField("이미지 미리보기 (클릭하여 차이점 위치 지정):", EditorStyles.boldLabel);
                
                // 이미지 크기 조절
                previewImageSize = EditorGUILayout.Slider("이미지 크기", previewImageSize, 200f, 700f);
                
                GUILayout.Space(5);
                
                // 두 이미지를 나란히 표시
                EditorGUILayout.BeginHorizontal();
                
                // Origin 이미지
                if (originalSprite != null)
                {
                    EditorGUILayout.BeginVertical(GUILayout.Width(previewImageSize + 20));
                    EditorGUILayout.LabelField("Origin 이미지", EditorStyles.boldLabel);
                    
                    Rect originRect = GUILayoutUtility.GetRect(previewImageSize, previewImageSize, GUILayout.ExpandWidth(false));
                    
                    if (originalSprite.texture != null)
                    {
                        EditorGUI.DrawPreviewTexture(originRect, originalSprite.texture);
                        DrawDifferenceMarkers(originRect, manualDifference1, manualDifference2, selectedDifferenceIndex);
                        
                        // 클릭 이벤트 처리
                        HandleImageClick(originRect, ref manualDifference1, ref manualDifference2, selectedDifferenceIndex);
                    }
                    EditorGUILayout.EndVertical();
                }
                
                GUILayout.Space(10);
                
                // Diff 이미지
                if (differenceSprite != null)
                {
                    EditorGUILayout.BeginVertical(GUILayout.Width(previewImageSize + 20));
                    EditorGUILayout.LabelField("Diff 이미지", EditorStyles.boldLabel);
                    
                    Rect diffRect = GUILayoutUtility.GetRect(previewImageSize, previewImageSize, GUILayout.ExpandWidth(false));
                    
                    if (differenceSprite.texture != null)
                    {
                        EditorGUI.DrawPreviewTexture(diffRect, differenceSprite.texture);
                        DrawDifferenceMarkers(diffRect, manualDifference1, manualDifference2, selectedDifferenceIndex);
                        
                        // 클릭 이벤트 처리
                        HandleImageClick(diffRect, ref manualDifference1, ref manualDifference2, selectedDifferenceIndex);
                    }
                    EditorGUILayout.EndVertical();
                }
                
                EditorGUILayout.EndHorizontal();
                
                GUILayout.Space(10);
            }
            
            // 슬라이더로 좌표 입력
            EditorGUILayout.LabelField("슬라이더로 좌표 입력:", EditorStyles.boldLabel);
            
            if (selectedDifferenceIndex == 0)
            {
                EditorGUILayout.LabelField("첫 번째 차이점:");
                manualDifference1.x = EditorGUILayout.Slider("X 좌표", manualDifference1.x, 0f, 1f);
                manualDifference1.y = EditorGUILayout.Slider("Y 좌표", manualDifference1.y, 0f, 1f);
                EditorGUILayout.LabelField($"현재 좌표: ({manualDifference1.x:F3}, {manualDifference1.y:F3})");
            }
            else
            {
                EditorGUILayout.LabelField("두 번째 차이점:");
                manualDifference2.x = EditorGUILayout.Slider("X 좌표", manualDifference2.x, 0f, 1f);
                manualDifference2.y = EditorGUILayout.Slider("Y 좌표", manualDifference2.y, 0f, 1f);
                EditorGUILayout.LabelField($"현재 좌표: ({manualDifference2.x:F3}, {manualDifference2.y:F3})");
            }
            
            GUILayout.Space(10);
            
            if (GUILayout.Button("수동 입력으로 JSON 저장", GUILayout.Height(30)))
            {
                SaveManualDifferences();
            }
        }
        else
        {
            // 자동 찾기 모드
            EditorGUILayout.LabelField("비교 설정", EditorStyles.boldLabel);
            threshold = EditorGUILayout.Slider("차이 감지 임계값", threshold, 0.05f, 0.5f);
            EditorGUILayout.HelpBox("높을수록 명확한 차이만 감지합니다. (권장: 0.15~0.25)", MessageType.Info);
            
            blockSize = EditorGUILayout.IntSlider("블록 크기 (픽셀)", blockSize, 15, 60);
            EditorGUILayout.HelpBox("큰 값일수록 대략적으로 감지합니다. (권장: 25~40)", MessageType.Info);
            
            minBlockCount = EditorGUILayout.IntField("최소 차이점 블록 개수", minBlockCount);
            EditorGUILayout.HelpBox("이 개수보다 적은 블록 그룹은 무시됩니다. (권장: 3~8)", MessageType.Info);

            GUILayout.Space(20);

            // 버튼 - 단일 Question 처리
            EditorGUILayout.LabelField("단일 Question 처리", EditorStyles.boldLabel);
            
            if (GUILayout.Button("차이점 찾기 및 JSON 저장", GUILayout.Height(30)))
            {
                FindAndSaveDifferences();
            }
        }

        GUILayout.Space(10);

        // 경로 안내 (이미 위에서 계산됨)
        EditorGUILayout.HelpBox(
            $"JSON 파일 저장 위치:\n{jsonSavePath}",
            MessageType.Info
        );
    }

    private void FindAndSaveDifferences()
    {
        // 경로 타입에 따라 경로 설정
        string originalImagePath;
        string differenceImagePath;
        string pathWithoutFile;
        
        if (pathType == PathType.FailCompareImage)
        {
            originalImagePath = $"CompareImage/FailCompareImage/Pair{pairNumber}/origin";
            differenceImagePath = $"CompareImage/FailCompareImage/Pair{pairNumber}/diff";
            pathWithoutFile = $"CompareImage/FailCompareImage/Pair{pairNumber}";
        }
        else
        {
            originalImagePath = $"CompareImage/SuccessCompare/Question{pairNumber}/origin";
            differenceImagePath = $"CompareImage/SuccessCompare/Question{pairNumber}/diff";
            pathWithoutFile = $"CompareImage/SuccessCompare/Question{pairNumber}";
        }
        
        // 먼저 텍스처 임포트 설정 자동 변경 시도
        bool originalSetup = SetupTextureImportSettings(originalImagePath);
        bool diffSetup = SetupTextureImportSettings(differenceImagePath);

        // 재임포트 후 다시 로드
        AssetDatabase.Refresh();
        System.Threading.Thread.Sleep(200); // 재임포트 완료 대기

        Sprite originalSprite = Resources.Load<Sprite>(originalImagePath);
        Sprite differenceSprite = Resources.Load<Sprite>(differenceImagePath);

        if (originalSprite == null || differenceSprite == null)
        {
            EditorUtility.DisplayDialog(
                "오류",
                "이미지를 찾을 수 없습니다!\n\n" +
                $"원본: {originalImagePath}\n" +
                $"차이: {differenceImagePath}\n\n" +
                "Resources 폴더에 이미지 파일(origin.jpg/png, diff.jpg/png)이 있는지 확인해주세요.",
                "확인"
            );
            return;
        }

        // 텍스처 읽기 가능한지 확인
        if (!originalSprite.texture.isReadable || !differenceSprite.texture.isReadable)
        {
            EditorUtility.DisplayDialog(
                "오류",
                "텍스처가 읽기 가능하지 않습니다!\n\n" +
                "자동 설정 변경이 실패했습니다. 수동으로:\n" +
                "1. Texture Type을 'Sprite (2D and UI)'로 설정\n" +
                "2. 'Read/Write Enabled' 체크\n" +
                "3. Apply 클릭",
                "확인"
            );
            return;
        }

        // 차이점 찾기
        List<DifferencePoint> differences = ImageComparer.FindDifferences(
            originalSprite,
            differenceSprite,
            threshold,
            blockSize,
            minBlockCount
        );

        // 차이점이 정확히 2개가 아니면 실패
        if (differences.Count != 2)
        {
            EditorUtility.DisplayDialog(
                "결과",
                $"차이점 개수가 올바르지 않습니다!\n\n" +
                $"발견된 차이점: {differences.Count}개\n" +
                $"필요한 차이점: 2개\n\n" +
                $"임계값이나 블록 크기를 조정해주세요.",
                "확인"
            );
            return;
        }

        // QuestionData 생성
        QuestionData data = new QuestionData
        {
            questionNumber = pairNumber,
            totalDifferences = differences.Count,
            differences = differences
        };

        // JSON 저장 경로 결정 (이미 위에서 pathWithoutFile 선언됨)
        string fullPath = Path.Combine(Application.dataPath, "Resources", pathWithoutFile);
        
        if (!Directory.Exists(fullPath))
        {
            Directory.CreateDirectory(fullPath);
        }
        
        string jsonFilePath = Path.Combine(fullPath, "data.json");
        string json = JsonUtility.ToJson(data, true);
        File.WriteAllText(jsonFilePath, json);
        
        AssetDatabase.Refresh();
        string jsonSavePath = $"Assets/Resources/{pathWithoutFile}/data.json";

        EditorUtility.DisplayDialog(
            "완료",
            $"{differences.Count}개의 차이점을 찾아 JSON 파일로 저장했습니다!\n\n" +
            $"저장 위치: {jsonSavePath}",
            "확인"
        );
    }

    /// <summary>
    /// 스테이지 내 모든 Question에 대해 차이점 찾기 (사용 안 함 - 제거 예정)
    /// </summary>
    private void FindAllDifferencesInStage(int themeNum, int stageNum)
    {
        string stageFolderPath = Path.Combine(
            Application.dataPath, 
            "Resources", 
            "Stages", 
            $"Theme{themeNum}", 
            $"Stage{stageNum}"
        );

        if (!Directory.Exists(stageFolderPath))
        {
            EditorUtility.DisplayDialog(
                "오류",
                $"스테이지 폴더를 찾을 수 없습니다:\n{stageFolderPath}",
                "확인"
            );
            return;
        }

        // Question 폴더 찾기
        string[] questionDirs = Directory.GetDirectories(stageFolderPath, "Question*");
        
        if (questionDirs.Length == 0)
        {
            EditorUtility.DisplayDialog(
                "결과",
                $"Question 폴더를 찾을 수 없습니다:\n{stageFolderPath}",
                "확인"
            );
            return;
        }

        // 진행 상황 표시
        int successCount = 0;
        int failCount = 0;
        List<string> failedQuestions = new List<string>();

        for (int i = 0; i < questionDirs.Length; i++)
        {
            string questionDir = questionDirs[i];
            string questionName = Path.GetFileName(questionDir);
            
            // Question 번호 추출 (Question1 -> 1)
            if (int.TryParse(questionName.Replace("Question", ""), out int qNum))
            {
                // 진행률 표시
                float progress = (float)i / questionDirs.Length;
                EditorUtility.DisplayProgressBar(
                    "차이점 찾기 진행 중",
                    $"처리 중: {questionName} ({i + 1}/{questionDirs.Length})",
                    progress
                );

                // 이미지 경로 확인
                string resourcesPath = $"Stages/Theme{themeNum}/Stage{stageNum}/Question{qNum}";
                string originalPath = $"{resourcesPath}/origin";
                string diffPath = $"{resourcesPath}/diff";

                // 텍스처 임포트 설정 자동 변경 시도
                SetupTextureImportSettings(originalPath);
                SetupTextureImportSettings(diffPath);

                // 재임포트 후 다시 로드
                AssetDatabase.Refresh();
                System.Threading.Thread.Sleep(50); // 재임포트 완료 대기

                Sprite originalSprite = Resources.Load<Sprite>(originalPath);
                Sprite diffSprite = Resources.Load<Sprite>(diffPath);

                if (originalSprite != null && diffSprite != null)
                {
                    // 텍스처 읽기 가능한지 확인
                    if (originalSprite.texture.isReadable && diffSprite.texture.isReadable)
                    {
                        // 차이점 찾기
                        List<DifferencePoint> differences = ImageComparer.FindDifferences(
                            originalSprite,
                            diffSprite,
                            threshold,
                            blockSize,
                            minBlockCount
                        );

                        // 차이점이 정확히 2개여야 성공
                        if (differences.Count == 2)
                        {
                            // QuestionData 생성 및 저장
                            QuestionData data = new QuestionData
                            {
                                questionNumber = qNum,
                                totalDifferences = differences.Count,
                                differences = differences
                            };

                            QuestionDataLoader.SaveQuestionData(data, themeNum, stageNum, qNum);
                            successCount++;
                        }
                        else
                        {
                            failCount++;
                            failedQuestions.Add($"{questionName} (차이점 {differences.Count}개, 필요: 2개)");
                        }
                    }
                    else
                    {
                        failCount++;
                        failedQuestions.Add($"{questionName} (텍스처 읽기 불가)");
                    }
                }
                else
                {
                    failCount++;
                    failedQuestions.Add($"{questionName} (이미지 없음)");
                }
            }
        }

        EditorUtility.ClearProgressBar();

        // 결과 표시
        string resultMessage = $"처리 완료!\n\n";
        resultMessage += $"성공: {successCount}개\n";
        resultMessage += $"실패: {failCount}개";

        if (failedQuestions.Count > 0)
        {
            resultMessage += "\n\n실패한 Question:\n";
            resultMessage += string.Join("\n", failedQuestions);
        }

        EditorUtility.DisplayDialog("스테이지 전체 처리 완료", resultMessage, "확인");
    }

    /// <summary>
    /// 텍스처 임포트 설정을 자동으로 변경
    /// </summary>
    private bool SetupTextureImportSettings(string resourcesPath)
    {
        // Resources 경로를 Assets 경로로 변환
        string assetPathJpg = $"Assets/Resources/{resourcesPath}.jpg";
        string assetPathJpeg = $"Assets/Resources/{resourcesPath}.jpeg";
        string assetPathPng = $"Assets/Resources/{resourcesPath}.png";
        
        string assetPath = null;
        
        // JPG, JPEG 또는 PNG 파일 확인
        if (File.Exists(assetPathJpg))
        {
            assetPath = assetPathJpg;
        }
        else if (File.Exists(assetPathJpeg))
        {
            assetPath = assetPathJpeg;
        }
        else if (File.Exists(assetPathPng))
        {
            assetPath = assetPathPng;
        }
        else
        {
            // 확장자 없이도 확인
            string pathWithoutExt = $"Assets/Resources/{resourcesPath}";
            if (File.Exists($"{pathWithoutExt}.jpg"))
            {
                assetPath = $"{pathWithoutExt}.jpg";
            }
            else if (File.Exists($"{pathWithoutExt}.jpeg"))
            {
                assetPath = $"{pathWithoutExt}.jpeg";
            }
            else if (File.Exists($"{pathWithoutExt}.png"))
            {
                assetPath = $"{pathWithoutExt}.png";
            }
        }

        if (assetPath == null || !File.Exists(assetPath))
        {
            return false;
        }

        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer == null)
        {
            return false;
        }

        // 설정 변경이 필요한지 확인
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

        // 설정이 변경되었으면 저장 및 재임포트
        if (needsUpdate)
        {
            importer.SaveAndReimport();
            Debug.Log($"텍스처 설정 자동 변경 완료: {assetPath}");
        }

        return true;
    }

    /// <summary>
    /// 차이점 마커 그리기
    /// </summary>
    private void DrawDifferenceMarkers(Rect imageRect, Vector2 diff1, Vector2 diff2, int selectedIndex)
    {
        float markerSize = 10f;
        
        // 현재 선택된 차이점 (빨간색)
        Vector2 currentDiff = selectedIndex == 0 ? diff1 : diff2;
        Vector2 markerPos = new Vector2(
            imageRect.x + currentDiff.x * imageRect.width,
            imageRect.y + (1f - currentDiff.y) * imageRect.height // Y축 반전 (Unity 좌표계)
        );
        EditorGUI.DrawRect(new Rect(markerPos.x - markerSize/2, markerPos.y - markerSize/2, markerSize, markerSize), Color.red);
        
        // 다른 차이점 (노란색)
        Vector2 otherDiff = selectedIndex == 0 ? diff2 : diff1;
        Vector2 otherMarkerPos = new Vector2(
            imageRect.x + otherDiff.x * imageRect.width,
            imageRect.y + (1f - otherDiff.y) * imageRect.height
        );
        EditorGUI.DrawRect(new Rect(otherMarkerPos.x - markerSize/2, otherMarkerPos.y - markerSize/2, markerSize, markerSize), Color.yellow);
    }

    /// <summary>
    /// 이미지 클릭 이벤트 처리
    /// </summary>
    private void HandleImageClick(Rect imageRect, ref Vector2 diff1, ref Vector2 diff2, int selectedIndex)
    {
        Event currentEvent = Event.current;
        if (currentEvent.type == EventType.MouseDown && imageRect.Contains(currentEvent.mousePosition))
        {
            // 클릭 위치를 정규화된 좌표로 변환
            Vector2 localPos = currentEvent.mousePosition - imageRect.position;
            float normalizedX = localPos.x / imageRect.width;
            float normalizedY = 1f - (localPos.y / imageRect.height); // Y축 반전
            
            // 선택된 차이점 업데이트
            if (selectedIndex == 0)
            {
                diff1 = new Vector2(normalizedX, normalizedY);
            }
            else
            {
                diff2 = new Vector2(normalizedX, normalizedY);
            }
            
            currentEvent.Use();
            Repaint();
        }
    }

    /// <summary>
    /// 수동 입력한 차이점을 JSON 파일로 저장
    /// </summary>
    private void SaveManualDifferences()
    {
        // QuestionData 생성
        QuestionData data = new QuestionData
        {
            questionNumber = pairNumber,
            totalDifferences = 2,
            differences = new List<DifferencePoint>
            {
                new DifferencePoint(manualDifference1.x, manualDifference1.y),
                new DifferencePoint(manualDifference2.x, manualDifference2.y)
            }
        };

        // JSON 저장 경로 결정 (경로 타입에 따라)
        string pathWithoutFile;
        if (pathType == PathType.FailCompareImage)
        {
            pathWithoutFile = $"CompareImage/FailCompareImage/Pair{pairNumber}";
        }
        else
        {
            pathWithoutFile = $"CompareImage/SuccessCompare/Question{pairNumber}";
        }
        
        string fullPath = Path.Combine(Application.dataPath, "Resources", pathWithoutFile);
        
        if (!Directory.Exists(fullPath))
        {
            Directory.CreateDirectory(fullPath);
        }
        
        string jsonFilePath = Path.Combine(fullPath, "data.json");
        string json = JsonUtility.ToJson(data, true);
        File.WriteAllText(jsonFilePath, json);
        
        AssetDatabase.Refresh();
        string jsonSavePath = $"Assets/Resources/{pathWithoutFile}/data.json";

        EditorUtility.DisplayDialog(
            "완료",
            $"수동 입력한 차이점을 JSON 파일로 저장했습니다!\n\n" +
            $"저장 위치: {jsonSavePath}\n\n" +
            $"차이점 1: ({manualDifference1.x:F3}, {manualDifference1.y:F3})\n" +
            $"차이점 2: ({manualDifference2.x:F3}, {manualDifference2.y:F3})",
            "확인"
        );
    }
}

