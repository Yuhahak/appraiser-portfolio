using UnityEngine;
using System.Collections.Generic;
using System.Collections;

/// <summary>
/// 두 이미지를 비교하여 차이점을 자동으로 찾는 클래스
/// </summary>
public class ImageComparer
{
    /// <summary>
    /// 두 이미지를 비교하여 차이점 찾기 (블록 단위 비교)
    /// </summary>
    /// <param name="originalSprite">원본 이미지</param>
    /// <param name="differenceSprite">차이 이미지</param>
    /// <param name="threshold">차이 감지 임계값 (0~1, 낮을수록 민감)</param>
    /// <param name="blockSize">블록 크기 (픽셀, 큰 값일수록 대략적으로 감지)</param>
    /// <param name="minBlockCount">최소 차이점 블록 개수</param>
    /// <returns>차이점 리스트</returns>
    public static List<DifferencePoint> FindDifferences(
        Sprite originalSprite, 
        Sprite differenceSprite, 
        float threshold = 0.15f,
        int blockSize = 30,
        int minBlockCount = 5)
    {
        List<DifferencePoint> differences = new List<DifferencePoint>();

        if (originalSprite == null || differenceSprite == null)
        {
            Debug.LogError("이미지가 null입니다!");
            return differences;
        }

        // 텍스처 가져오기
        Texture2D originalTex = originalSprite.texture;
        Texture2D diffTex = differenceSprite.texture;

        // 텍스처가 읽기 가능한지 확인
        if (!originalTex.isReadable || !diffTex.isReadable)
        {
            Debug.LogError("텍스처가 읽기 가능하지 않습니다! Import Settings에서 'Read/Write Enabled'를 체크하세요.");
            return differences;
        }

        // 이미지 크기 확인
        int width = Mathf.Min(originalTex.width, diffTex.width);
        int height = Mathf.Min(originalTex.height, diffTex.height);

        // 스프라이트의 실제 영역 가져오기
        Rect originalRect = originalSprite.textureRect;
        Rect diffRect = differenceSprite.textureRect;

        // 블록 단위로 나누기
        int blocksX = Mathf.CeilToInt((float)width / blockSize);
        int blocksY = Mathf.CeilToInt((float)height / blockSize);

        // 차이점이 있는 블록 마킹
        bool[,] differenceBlocks = new bool[blocksX, blocksY];

        // 블록 단위로 비교
        for (int blockY = 0; blockY < blocksY; blockY++)
        {
            for (int blockX = 0; blockX < blocksX; blockX++)
            {
                // 블록의 평균 색상 계산
                Color originalAvg = GetBlockAverageColor(originalTex, originalRect, blockX, blockY, blockSize, width, height);
                Color diffAvg = GetBlockAverageColor(diffTex, diffRect, blockX, blockY, blockSize, width, height);

                // 색상 차이 계산
                float colorDifference = ColorDifference(originalAvg, diffAvg);
                
                // 임계값보다 크고, 인접 블록도 확인하여 노이즈 필터링
                if (colorDifference > threshold)
                {
                    // 인접 블록도 차이가 있는지 확인 (노이즈 필터링)
                    int adjacentDiffCount = CountAdjacentDifferences(originalTex, diffTex, originalRect, diffRect, 
                        blockX, blockY, blocksX, blocksY, blockSize, width, height, threshold);
                    
                    // 인접 블록 중 일부라도 차이가 있으면 진짜 차이로 인정
                    if (adjacentDiffCount >= 1)
                    {
                        differenceBlocks[blockX, blockY] = true;
                    }
                }
            }
        }

        // 차이점 그룹 찾기 (연결된 블록들을 하나로 묶기)
        List<List<Vector2Int>> differenceGroups = FindDifferenceGroups(differenceBlocks, blocksX, blocksY, minBlockCount);

        // 각 그룹을 차이점으로 변환
        foreach (var group in differenceGroups)
        {
            if (group.Count < minBlockCount) continue;

            // 그룹의 중심점 계산 (블록 좌표 기준)
            Vector2 blockCenter = CalculateGroupCenter(group);
            
            // 블록 중심을 픽셀 좌표로 변환
            float pixelX = (blockCenter.x + 0.5f) * blockSize;
            float pixelY = (blockCenter.y + 0.5f) * blockSize;
            
            // 정규화된 좌표로 변환 (0~1)
            float normalizedX = pixelX / width;
            float normalizedY = pixelY / height;
            
            // 반경은 항상 0.1로 고정 (코드에서 사용)
            differences.Add(new DifferencePoint(normalizedX, normalizedY));
        }
        return differences;
    }

    /// <summary>
    /// 인접 블록의 차이 개수 확인 (노이즈 필터링)
    /// </summary>
    private static int CountAdjacentDifferences(Texture2D originalTex, Texture2D diffTex, Rect originalRect, Rect diffRect,
        int blockX, int blockY, int blocksX, int blocksY, int blockSize, int totalWidth, int totalHeight, float threshold)
    {
        int diffCount = 0;
        
        // 현재 블록과 인접한 블록들 확인 (8방향)
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                int adjX = blockX + dx;
                int adjY = blockY + dy;
                
                if (adjX < 0 || adjX >= blocksX || adjY < 0 || adjY >= blocksY) continue;
                
                Color originalAvg = GetBlockAverageColor(originalTex, originalRect, adjX, adjY, blockSize, totalWidth, totalHeight);
                Color diffAvg = GetBlockAverageColor(diffTex, diffRect, adjX, adjY, blockSize, totalWidth, totalHeight);
                
                if (ColorDifference(originalAvg, diffAvg) > threshold * 0.8f) // 약간 낮은 임계값
                {
                    diffCount++;
                }
            }
        }
        
        return diffCount;
    }

    /// <summary>
    /// 블록의 평균 색상 계산
    /// </summary>
    private static Color GetBlockAverageColor(Texture2D texture, Rect spriteRect, int blockX, int blockY, int blockSize, int totalWidth, int totalHeight)
    {
        int startX = blockX * blockSize;
        int startY = blockY * blockSize;
        int endX = Mathf.Min(startX + blockSize, totalWidth);
        int endY = Mathf.Min(startY + blockSize, totalHeight);

        float r = 0, g = 0, b = 0, a = 0;
        int sampleCount = 0;

        // 블록 내 샘플링 (모든 픽셀을 다 보지 않고 일부만 샘플링)
        int sampleStep = Mathf.Max(1, blockSize / 4); // 블록 크기의 1/4 간격으로 샘플링

        for (int y = startY; y < endY; y += sampleStep)
        {
            for (int x = startX; x < endX; x += sampleStep)
            {
                // 스프라이트 영역 내의 픽셀 색상 가져오기
                int texX = (int)(spriteRect.x + x * (spriteRect.width / totalWidth));
                int texY = (int)(spriteRect.y + y * (spriteRect.height / totalHeight));
                
                Color pixelColor = texture.GetPixel(texX, texY);
                r += pixelColor.r;
                g += pixelColor.g;
                b += pixelColor.b;
                a += pixelColor.a;
                sampleCount++;
            }
        }

        if (sampleCount == 0) return Color.clear;

        return new Color(r / sampleCount, g / sampleCount, b / sampleCount, a / sampleCount);
    }

    /// <summary>
    /// 두 색상의 차이 계산 (개선된 버전 - 노이즈 필터링)
    /// </summary>
    private static float ColorDifference(Color c1, Color c2)
    {
        // RGB 차이 계산
        float rDiff = Mathf.Abs(c1.r - c2.r);
        float gDiff = Mathf.Abs(c1.g - c2.g);
        float bDiff = Mathf.Abs(c1.b - c2.b);
        
        // 최대 차이값 사용 (하나의 채널이라도 크게 다르면 차이로 인정)
        float maxDiff = Mathf.Max(rDiff, gDiff, bDiff);
        
        // 평균 차이도 고려하되 가중치 낮게
        float avgDiff = (rDiff + gDiff + bDiff) / 3f;
        
        // 최대 차이에 더 가중치를 줘서 명확한 차이만 감지
        float finalDiff = maxDiff * 0.7f + avgDiff * 0.3f;
        
        // 작은 차이는 무시 (노이즈 필터링)
        if (finalDiff < 0.05f) return 0f;
        
        return finalDiff;
    }

    /// <summary>
    /// 연결된 차이점 그룹 찾기 (Flood Fill 알고리즘)
    /// </summary>
    private static List<List<Vector2Int>> FindDifferenceGroups(bool[,] differenceMap, int width, int height, int minSize)
    {
        List<List<Vector2Int>> groups = new List<List<Vector2Int>>();
        bool[,] visited = new bool[width, height];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (differenceMap[x, y] && !visited[x, y])
                {
                    List<Vector2Int> group = new List<Vector2Int>();
                    FloodFill(differenceMap, visited, width, height, x, y, group);
                    
                    if (group.Count >= minSize)
                    {
                        groups.Add(group);
                    }
                }
            }
        }

        return groups;
    }

    /// <summary>
    /// Flood Fill 알고리즘으로 연결된 픽셀 찾기
    /// </summary>
    private static void FloodFill(bool[,] map, bool[,] visited, int width, int height, int startX, int startY, List<Vector2Int> group)
    {
        Stack<Vector2Int> stack = new Stack<Vector2Int>();
        stack.Push(new Vector2Int(startX, startY));

        while (stack.Count > 0)
        {
            Vector2Int current = stack.Pop();
            int x = current.x;
            int y = current.y;

            if (x < 0 || x >= width || y < 0 || y >= height) continue;
            if (visited[x, y] || !map[x, y]) continue;

            visited[x, y] = true;
            group.Add(current);

            // 4방향 탐색
            stack.Push(new Vector2Int(x + 1, y));
            stack.Push(new Vector2Int(x - 1, y));
            stack.Push(new Vector2Int(x, y + 1));
            stack.Push(new Vector2Int(x, y - 1));
        }
    }

    /// <summary>
    /// 그룹의 중심점 계산
    /// </summary>
    private static Vector2 CalculateGroupCenter(List<Vector2Int> group)
    {
        if (group.Count == 0) return Vector2.zero;

        float sumX = 0;
        float sumY = 0;

        foreach (var point in group)
        {
            sumX += point.x;
            sumY += point.y;
        }

        return new Vector2(sumX / group.Count, sumY / group.Count);
    }
}

