using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 문제 데이터 구조
/// </summary>
[Serializable]
public class QuestionData
{
    public int questionNumber;
    public int totalDifferences;
    public List<DifferencePoint> differences = new List<DifferencePoint>();
}

/// <summary>
/// 차이점 위치 정보
/// </summary>
[Serializable]
public class DifferencePoint
{
    public float x;  // 정규화된 X 좌표 (0~1)
    public float y;  // 정규화된 Y 좌표 (0~1)
    // radius는 항상 0.1로 고정되어 코드에서 사용
    
    public DifferencePoint(float x, float y)
    {
        this.x = x;
        this.y = y;
    }
}


