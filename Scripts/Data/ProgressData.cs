using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// 진행 상황 데이터 구조
/// </summary>
[Serializable]
public class ProgressData
{
    // 클리어된 스테이지 정보 (테마번호 -> 최대 클리어 스테이지 번호)
    public Dictionary<int, int> clearedStages;
    
    // 잠금 해제된 테마 (테마 번호)
    public HashSet<int> unlockedThemes;
    
    // 클리어 도장 개수
    public int clearStamps = 0;
    
    // 랜덤 스테이지 클리어 날짜 (테마번호 -> 날짜 문자열 형식: "yyyy-MM-dd")
    public Dictionary<int, string> randomStageClearDates;
    
    // 퍼펙트 클리어된 스테이지 정보 (테마번호 -> 퍼펙트 클리어된 스테이지 번호들)
    public Dictionary<int, HashSet<int>> perfectClearedStages;
    
    // 스테이지 플레이 재화 (매일 2개씩 충전)
    public int playEnergy = 2;
    
    // 마지막 재화 갱신 날짜 (yyyy-MM-dd 형식)
    public string lastEnergyRefreshDate;

    // ===== 프로모션(매일 5회 플레이) 연속 달성 추적 =====
    // 마지막으로 "매일 5회 플레이 프로모션"을 성공적으로 지급받은 날짜 (yyyy-MM-dd)
    public string lastDaily5PlayPromotionDate = "";

    // "매일 5회 플레이 프로모션" 연속 달성 일수
    public int daily5PlayPromotionStreak = 0;

    // 현재 연속 달성 흐름에서 "연속 3일 달성 프로모션"을 이미 지급했는지 여부
    public bool daily5PlayPromotionStreakRewardGranted = false;

    // "연속 3일 달성 프로모션"을 계정(세이브) 기준으로 이미 1회라도 받았는지 여부 (평생 1회)
    public bool daily5PlayPromotionStreakRewardEverGranted = false;

    // 무한 모드 최고 층수 (서버 동기화 대상)
    public int infinityBestFloors = 0;
    
    /// <summary>
    /// 생성자 - IL2CPP 호환성을 위해 필드 초기화를 생성자에서 수행
    /// </summary>
    public ProgressData()
    {
        clearedStages = new Dictionary<int, int>();
        unlockedThemes = new HashSet<int>();
        randomStageClearDates = new Dictionary<int, string>();
        perfectClearedStages = new Dictionary<int, HashSet<int>>();
        clearStamps = 0;
        playEnergy = 2;
        lastEnergyRefreshDate = System.DateTime.Now.ToString("yyyy-MM-dd");

        lastDaily5PlayPromotionDate = "";
        daily5PlayPromotionStreak = 0;
        daily5PlayPromotionStreakRewardGranted = false;
        daily5PlayPromotionStreakRewardEverGranted = false;
        infinityBestFloors = 0;
    }
    
    /// <summary>
    /// 스테이지 키 생성 (테마번호_스테이지번호)
    /// </summary>
    public static string GetStageKey(int themeNumber, int stageNumber)
    {
        return $"{themeNumber}_{stageNumber}";
    }
    
    /// <summary>
    /// 클리어 도장 추가
    /// </summary>
    public void AddClearStamp(int amount = 1)
    {
        clearStamps += amount;
    }
    
    /// <summary>
    /// 클리어 도장 개수 반환
    /// </summary>
    public int GetClearStamps()
    {
        return clearStamps;
    }
    
    /// <summary>
    /// 클리어 도장 사용 (테마 해금)
    /// </summary>
    public bool UseClearStamps(int amount)
    {
        if (clearStamps >= amount)
        {
            clearStamps -= amount;
            return true;
        }
        return false;
    }
    
    /// <summary>
    /// 스테이지 클리어 여부 확인
    /// </summary>
    public bool IsStageCleared(int themeNumber, int stageNumber)
    {
        if (clearedStages == null || !clearedStages.ContainsKey(themeNumber))
            return false;
        
        // 최대 클리어 스테이지 번호가 현재 스테이지 번호 이상이면 클리어됨
        return clearedStages[themeNumber] >= stageNumber;
    }
    
    /// <summary>
    /// 스테이지 클리어 처리
    /// </summary>
    public void ClearStage(int themeNumber, int stageNumber)
    {
        if (clearedStages == null)
            clearedStages = new Dictionary<int, int>();
        
        // 최대 클리어 스테이지 번호 업데이트
        if (!clearedStages.ContainsKey(themeNumber) || clearedStages[themeNumber] < stageNumber)
        {
            clearedStages[themeNumber] = stageNumber;
        }
    }
    
    /// <summary>
    /// 테마 잠금 해제 여부 확인
    /// </summary>
    public bool IsThemeUnlocked(int themeNumber)
    {
        // 첫 번째 테마는 항상 잠금 해제
        if (themeNumber == 1)
            return true;
        
        if (unlockedThemes == null)
            return false;
        
        return unlockedThemes.Contains(themeNumber);
    }
    
    /// <summary>
    /// 테마 잠금 해제
    /// </summary>
    public void UnlockTheme(int themeNumber)
    {
        if (unlockedThemes == null)
            unlockedThemes = new HashSet<int>();
        unlockedThemes.Add(themeNumber);
    }
    
    /// <summary>
    /// 스테이지 잠금 해제 여부 확인
    /// </summary>
    public bool IsStageUnlocked(int themeNumber, int stageNumber)
    {
        // 유효성 검사
        if (stageNumber <= 0)
        {
            Debug.LogError($"[ProgressData] 잘못된 stageNumber: {stageNumber}");
            return false;
        }
        
        // 첫 번째 스테이지는 항상 잠금 해제
        if (stageNumber == 1)
            return true;
        
        // 이전 스테이지가 클리어되었는지 확인 (순차적 클리어 방식)
        return IsStageCleared(themeNumber, stageNumber - 1);
    }
    
    /// <summary>
    /// 랜덤 스테이지 클리어 여부 확인 (오늘 클리어했는지)
    /// </summary>
    public bool IsRandomStageClearedToday(int themeNumber)
    {
        if (randomStageClearDates == null)
            return false;
        
        if (!randomStageClearDates.ContainsKey(themeNumber))
            return false;
        
        string today = System.DateTime.Now.ToString("yyyy-MM-dd");
        return randomStageClearDates[themeNumber] == today;
    }
    
    /// <summary>
    /// 랜덤 스테이지 클리어 처리
    /// </summary>
    public void ClearRandomStage(int themeNumber)
    {
        if (randomStageClearDates == null)
            randomStageClearDates = new Dictionary<int, string>();
        
        string today = System.DateTime.Now.ToString("yyyy-MM-dd");
        randomStageClearDates[themeNumber] = today;
    }
    
    /// <summary>
    /// 오래된 랜덤 스테이지 클리어 기록 정리 (날짜가 바뀐 경우)
    /// </summary>
    public void CleanOldRandomStageRecords()
    {
        if (randomStageClearDates == null || randomStageClearDates.Count == 0)
            return;
        
        string today = System.DateTime.Now.ToString("yyyy-MM-dd");
        var keysToRemove = randomStageClearDates.Where(kvp => kvp.Value != today).Select(kvp => kvp.Key).ToList();
        foreach (var key in keysToRemove)
        {
            randomStageClearDates.Remove(key);
        }
    }
    
    /// <summary>
    /// 퍼펙트 클리어 여부 확인
    /// </summary>
    public bool IsPerfectCleared(int themeNumber, int stageNumber)
    {
        if (perfectClearedStages == null || !perfectClearedStages.ContainsKey(themeNumber))
            return false;
        
        return perfectClearedStages[themeNumber].Contains(stageNumber);
    }
    
    /// <summary>
    /// 퍼펙트 클리어 처리
    /// </summary>
    public void ClearPerfectStage(int themeNumber, int stageNumber)
    {
        if (perfectClearedStages == null)
            perfectClearedStages = new Dictionary<int, HashSet<int>>();
        
        if (!perfectClearedStages.ContainsKey(themeNumber))
            perfectClearedStages[themeNumber] = new HashSet<int>();
        
        perfectClearedStages[themeNumber].Add(stageNumber);
    }
}
