using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace DistributedLock.Tests.Helpers
{
    /// <summary>
    /// 测试辅助工具类
    /// </summary>
    public static class TestHelper
    {
        /// <summary>
        /// 生成唯一的测试资源名称
        /// </summary>
        public static string GenerateUniqueName(string prefix = "test")
        {
            return $"{prefix}-{Guid.NewGuid()}";
        }

        /// <summary>
        /// 生成指定数量的唯一名称
        /// </summary>
        public static List<string> GenerateUniqueNames(int count, string prefix = "test")
        {
            var names = new List<string>();
            for (int i = 0; i < count; i++)
            {
                names.Add($"{prefix}-{i}-{Guid.NewGuid()}");
            }
            return names;
        }

        /// <summary>
        /// 重试执行操作直到成功或超时
        /// </summary>
        public static async Task<T> RetryAsync<T>(
            Func<Task<T>> operation,
            int maxAttempts = 3,
            int delayMilliseconds = 100)
        {
            Exception lastException = null;
            
            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                try
                {
                    return await operation();
                }
                catch (Exception ex)
                {
                    lastException = ex;
                    if (attempt < maxAttempts - 1)
                    {
                        await Task.Delay(delayMilliseconds);
                    }
                }
            }
            
            throw new Exception(
                $"操作在 {maxAttempts} 次尝试后失败", 
                lastException);
        }

        /// <summary>
        /// 等待条件满足或超时
        /// </summary>
        public static async Task<bool> WaitForConditionAsync(
            Func<Task<bool>> condition,
            int timeoutMilliseconds = 5000,
            int pollIntervalMilliseconds = 100)
        {
            var startTime = DateTime.UtcNow;
            
            while ((DateTime.UtcNow - startTime).TotalMilliseconds < timeoutMilliseconds)
            {
                if (await condition())
                {
                    return true;
                }
                
                await Task.Delay(pollIntervalMilliseconds);
            }
            
            return false;
        }

        /// <summary>
        /// 执行并测量操作的执行时间
        /// </summary>
        public static async Task<(T Result, TimeSpan Duration)> MeasureAsync<T>(
            Func<Task<T>> operation)
        {
            var startTime = DateTime.UtcNow;
            var result = await operation();
            var duration = DateTime.UtcNow - startTime;
            
            return (result, duration);
        }

        /// <summary>
        /// 清理测试资源
        /// </summary>
        public static async Task CleanupLocksAsync(
            DistributedLockManager lockManager,
            IEnumerable<string> lockNames)
        {
            foreach (var lockName in lockNames)
            {
                try
                {
                    await lockManager.ReleaseLockAsync(lockName);
                }
                catch
                {
                    // 忽略清理错误
                }
            }
        }

        /// <summary>
        /// 验证锁是否存在
        /// </summary>
        public static async Task<bool> LockExistsAsync(
            DistributedLockManager lockManager,
            string lockName)
        {
            try
            {
                var blobClient = lockManager.LockContainerClient.GetBlobClient(lockName);
                var exists = await blobClient.ExistsAsync();
                return exists.Value;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 获取锁的所有者 ID
        /// </summary>
        public static async Task<string> GetLockOwnerAsync(
            DistributedLockManager lockManager,
            string lockName)
        {
            try
            {
                var blobClient = lockManager.LockContainerClient.GetBlobClient(lockName);
                var properties = await blobClient.GetPropertiesAsync();
                var lockRecord = new LockRecord(properties.Value.Metadata);
                return lockRecord.OwnerId;
            }
            catch
            {
                return null;
            }
        }
    }

    /// <summary>
    /// 测试数据生成器
    /// </summary>
    public static class TestDataGenerator
    {
        private static readonly Random _random = new Random();

        /// <summary>
        /// 生成随机字符串
        /// </summary>
        public static string GenerateRandomString(int length = 10)
        {
            const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
            var stringChars = new char[length];
            
            for (int i = 0; i < length; i++)
            {
                stringChars[i] = chars[_random.Next(chars.Length)];
            }
            
            return new string(stringChars);
        }

        /// <summary>
        /// 生成随机整数
        /// </summary>
        public static int GenerateRandomInt(int min = 0, int max = 100)
        {
            return _random.Next(min, max);
        }

        /// <summary>
        /// 生成随机任务名称列表
        /// </summary>
        public static List<string> GenerateTaskNames(int count)
        {
            var tasks = new List<string>();
            for (int i = 0; i < count; i++)
            {
                tasks.Add($"task-{GenerateRandomString(5)}-{i}");
            }
            return tasks;
        }

        /// <summary>
        /// 生成随机节点名称列表
        /// </summary>
        public static List<string> GenerateNodeNames(int count)
        {
            var nodes = new List<string>();
            for (int i = 0; i < count; i++)
            {
                nodes.Add($"node-{GenerateRandomString(5)}-{i}");
            }
            return nodes;
        }
    }

    /// <summary>
    /// 性能测试辅助类
    /// </summary>
    public class PerformanceMetrics
    {
        public int TotalOperations { get; set; }
        public int SuccessfulOperations { get; set; }
        public int FailedOperations { get; set; }
        public TimeSpan TotalDuration { get; set; }
        public TimeSpan AverageDuration => TotalOperations > 0 
            ? TimeSpan.FromMilliseconds(TotalDuration.TotalMilliseconds / TotalOperations) 
            : TimeSpan.Zero;
        public TimeSpan MinDuration { get; set; } = TimeSpan.MaxValue;
        public TimeSpan MaxDuration { get; set; } = TimeSpan.MinValue;

        public void RecordOperation(bool success, TimeSpan duration)
        {
            TotalOperations++;
            if (success)
                SuccessfulOperations++;
            else
                FailedOperations++;
            
            TotalDuration += duration;
            
            if (duration < MinDuration)
                MinDuration = duration;
            
            if (duration > MaxDuration)
                MaxDuration = duration;
        }

        public override string ToString()
        {
            return $"Total: {TotalOperations}, Success: {SuccessfulOperations}, " +
                   $"Failed: {FailedOperations}, Avg: {AverageDuration.TotalMilliseconds:F2}ms, " +
                   $"Min: {MinDuration.TotalMilliseconds:F2}ms, Max: {MaxDuration.TotalMilliseconds:F2}ms";
        }
    }
}
