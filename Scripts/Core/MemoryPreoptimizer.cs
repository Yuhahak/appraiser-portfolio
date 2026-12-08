using UnityEngine;

/// <summary>
/// 시작 시 메모리 사전 최적화
/// </summary>
public class MemoryPreoptimizer : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void OnBeforeSceneLoad()
    {
        OptimizeMemorySettings();
        StartupProfiler.MarkPhase("MemoryPreoptimizer_Complete");
    }
    
    /// <summary>
    /// 메모리 설정 최적화
    /// </summary>
    static void OptimizeMemorySettings()
    {
        
        // 텍스처 스트리밍 설정
        QualitySettings.streamingMipmapsActive = true;
        QualitySettings.streamingMipmapsMemoryBudget = 128; // MB (WebGL 최적화)
        
        // 오디오 설정 최적화
        AudioConfiguration config = AudioSettings.GetConfiguration();
        config.sampleRate = 22050; // 모바일/WebGL에서는 낮은 샘플레이트 사용
        config.speakerMode = AudioSpeakerMode.Stereo;
        config.dspBufferSize = 256; // 낮은 지연시간
        AudioSettings.Reset(config);
        
        // 가비지 컬렉션 최적화 (시작 시 한 번만)
        System.GC.Collect();
        System.GC.WaitForPendingFinalizers();
    }
}
