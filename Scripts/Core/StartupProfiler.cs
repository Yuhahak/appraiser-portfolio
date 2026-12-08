using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 시작 성능 측정 도구 (순수 static 클래스)
/// </summary>
public static class StartupProfiler
{
    private static float startTime;
    private static float awakeTime;
    private static float startMethodTime;
    private static List<(string phase, float time)> benchmarks = new List<(string, float)>();
    
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void OnBeforeSceneLoad()
    {
        startTime = Time.realtimeSinceStartup;
        MarkPhase("BeforeSceneLoad");
    }
    
    
    /// <summary>
    /// 성능 단계 마킹
    /// </summary>
    public static void MarkPhase(string phaseName)
    {
        float time = Time.realtimeSinceStartup;
        benchmarks.Add((phaseName, time));
    }
    
    /// <summary>
    /// 성능 리포트 생성
    /// </summary>
    public static void GenerateReport()
    {
        if (benchmarks.Count == 0)
        {
            return;
        }
        
        var report = new System.Text.StringBuilder();
        report.AppendLine("=== 시작 성능 리포트 ===");
        
        float previousTime = startTime;
        for (int i = 0; i < benchmarks.Count; i++)
        {
            var current = benchmarks[i];
            float deltaTime = current.time - previousTime;
            float totalTime = current.time - startTime;
            
            report.AppendLine($"{current.phase}: Total={totalTime:F3}s, Delta={deltaTime:F3}s");
            previousTime = current.time;
        }
        
        // 목표 시간과 비교
        float finalTime = benchmarks[benchmarks.Count - 1].time - startTime;
        report.AppendLine($"\n총 시작 시간: {finalTime:F3}초");
        
        if (finalTime < 2f)
        {
            report.AppendLine("✅ 우수: < 2초");
        }
        else if (finalTime < 3f)
        {
            report.AppendLine("✅ 양호: < 3초");
        }
        else if (finalTime < 5f)
        {
            report.AppendLine("⚠️ 최소: < 5초 (개선 권장)");
        }
        else
        {
            report.AppendLine("❌ 임계: > 5초 (개선 필수)");
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log(report.ToString());
#endif
    }
    
    /// <summary>
    /// 벤치마크 초기화
    /// </summary>
    public static void ClearBenchmarks()
    {
        benchmarks.Clear();
        startTime = 0f;
        awakeTime = 0f;
        startMethodTime = 0f;
    }
    
    /// <summary>
    /// 총 시작 시간 반환
    /// </summary>
    public static float GetTotalStartupTime()
    {
        if (benchmarks.Count == 0)
            return 0f;
        
        return benchmarks[benchmarks.Count - 1].time - startTime;
    }
}
