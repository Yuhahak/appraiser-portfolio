using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 10초 타이머를 관리하는 매니저
/// </summary>
public class TimerManager : MonoBehaviour
{
    [Header("UI 참조")]
    //[SerializeField] private TextMeshProUGUI timerText;
    [SerializeField] private Image progressBarFill;

    [Header("설정")]
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color warningColor = Color.yellow;
    [SerializeField] private Color dangerColor = Color.red;
    [SerializeField] private float dangerTime = 5f; // 경고 시작 시간
    [SerializeField] private float warningTime = 15f; // 경고 시작 시간

    private float currentTime;
    private float maxTime;
    private bool isRunning = false;
    private bool isPaused = false; // 일시정지 상태
    private System.Action onTimerEnd;

    // 프레임 제한 업데이트를 위한 변수
    private float updateInterval = 0.1f; // 0.1초마다 UI 업데이트 (10 FPS)
    private float lastUpdateTime = 0f; // 타이머 로직용 마지막 업데이트 시간
    private float lastUITime = 0f; // UI 업데이트용 마지막 시간
    private Color lastColor = Color.white; // 마지막 색상 (변경 감지용)

    void Update()
    {
        if (isRunning && !isPaused)
        {
            // 타이머 로직은 매 프레임 정확하게 업데이트
            UpdateTimer();
            
            // UI는 0.1초마다만 업데이트 (성능 최적화)
            if (Time.time - lastUITime >= updateInterval)
            {
                lastUITime = Time.time;
                UpdateUI();
            }
        }
    }

    /// <summary>
    /// 타이머 시작
    /// </summary>
    public void StartTimer(float time, System.Action onEnd)
    {
        maxTime = time;
        currentTime = time;
        isRunning = true;
        isPaused = false;
        onTimerEnd = onEnd;
        lastUpdateTime = Time.time;
        lastUITime = Time.time;
        
        UpdateUI();
    }

    /// <summary>
    /// 남은 시간을 유지한 채 타이머를 다시 진행 (도전 모드 문제 전환용)
    /// </summary>
    public void ContinueTimer(System.Action onEnd)
    {
        onTimerEnd = onEnd;
        isPaused = false;
        lastUpdateTime = Time.time;
        lastUITime = Time.time;

        if (currentTime > 0f)
        {
            isRunning = true;
        }
        else
        {
            currentTime = 0f;
            isRunning = false;
            onTimerEnd?.Invoke();
        }

        UpdateUI();
    }

    /// <summary>
    /// 타이머 정지
    /// </summary>
    public void StopTimer()
    {
        isRunning = false;
    }

    /// <summary>
    /// 타이머 업데이트
    /// </summary>
    private void UpdateTimer()
    {
        // 실제 경과 시간을 정확하게 반영
        currentTime -= Time.deltaTime;

        if (currentTime <= 0)
        {
            currentTime = 0;
            isRunning = false;
            onTimerEnd?.Invoke();
            // 타이머 종료 시 UI도 업데이트
            UpdateUI();
        }
    }

    /// <summary>
    /// UI 업데이트
    /// </summary>
    private void UpdateUI()
    {
        // 텍스트 업데이트
        /*if (timerText != null)
        {
            timerText.text = currentTime.ToString("F1");
            
            // 색상 변경
            if (currentTime <= 1f)
            {
                timerText.color = dangerColor;
            }
            else if (currentTime <= warningTime)
            {
                timerText.color = warningColor;
            }
            else
            {
                timerText.color = normalColor;
            }
        }*/

        // Progress Bar 업데이트
        if (progressBarFill != null)
        {
            float fillAmount = currentTime / maxTime;
            progressBarFill.fillAmount = fillAmount;

            // 색상 변경 (조건부로만 실행 - 성능 최적화)
            Color targetColor = normalColor;
            if (currentTime <= dangerTime)
            {
                targetColor = dangerColor;
            }
            else if (currentTime <= warningTime)
            {
                targetColor = warningColor;
            }

            // 색상이 변경된 경우에만 업데이트
            if (progressBarFill.color != targetColor)
            {
                progressBarFill.color = targetColor;
                lastColor = targetColor;
            }
        }
    }

    /// <summary>
    /// 남은 시간 반환
    /// </summary>
    public float GetRemainingTime()
    {
        return currentTime;
    }

    /// <summary>
    /// 타이머 실행 중인지 확인
    /// </summary>
    public bool IsRunning()
    {
        return isRunning;
    }

    /// <summary>
    /// 타이머 일시정지
    /// </summary>
    public void PauseTimer()
    {
        isPaused = true;
    }

    /// <summary>
    /// 타이머 재개
    /// </summary>
    public void ResumeTimer()
    {
        isPaused = false;
    }

    /// <summary>
    /// 타이머가 일시정지 상태인지 확인
    /// </summary>
    public bool IsPaused()
    {
        return isPaused;
    }

    /// <summary>
    /// 타이머 시간 감소
    /// </summary>
    public void ReduceTime(float seconds)
    {
        if (isRunning && !isPaused)
        {
            currentTime = Mathf.Max(0f, currentTime - seconds);
            
            // 시간이 0 이하가 되면 즉시 타이머 종료
            if (currentTime <= 0)
            {
                currentTime = 0;
                isRunning = false;
                onTimerEnd?.Invoke();
            }
            
            UpdateUI();
        }
    }

    /// <summary>
    /// 타이머 시간 증가 (최대 시간을 넘지 않도록 제한)
    /// </summary>
    public void AddTime(float seconds)
    {
        if (isRunning && !isPaused)
        {
            currentTime = Mathf.Min(currentTime + seconds, maxTime);
            UpdateUI();
        }
    }
}

