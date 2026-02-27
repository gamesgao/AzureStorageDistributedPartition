using FluentAssertions;
using System;
using System.Threading.Tasks;
using Xunit;

namespace DistributedLock.Tests
{
    /// <summary>
    /// 分布式锁管理器测试
    /// 测试锁的获取、释放、竞争、过期等场景
    /// </summary>
    public class DistributedLockManagerTests : IAsyncLifetime
    {
        private StorageAccountAccess _storageAccountAccess;
        private OwnerManager _ownerManager;
        private DistributedLockManager _lockManager;
        private readonly string _testLockName = $"test-lock-{Guid.NewGuid()}";

        public async Task InitializeAsync()
        {
            _storageAccountAccess = new StorageAccountAccess("UseDevelopmentStorage=true;");
            _ownerManager = new OwnerManager(_storageAccountAccess);
            _lockManager = new DistributedLockManager(_storageAccountAccess, _ownerManager);
            
            // 等待 Owner 注册
            await Task.Delay(100);
        }

        public async Task DisposeAsync()
        {
            // 清理测试数据
            try
            {
                await _lockManager.ReleaseLockAsync(_testLockName);
            }
            catch { }
        }

        [Fact]
        public async Task AcquireLock_ShouldSucceed_WhenLockIsAvailable()
        {
            // Arrange
            var lockName = $"{_testLockName}-acquire";

            // Act
            var result = await _lockManager.AcquireLockAsync(lockName);

            // Assert
            result.Should().BeTrue("锁应该被成功获取");

            // Cleanup
            await _lockManager.ReleaseLockAsync(lockName);
        }

        [Fact]
        public async Task ReleaseLock_ShouldSucceed_WhenOwnerReleasesLock()
        {
            // Arrange
            var lockName = $"{_testLockName}-release";
            await _lockManager.AcquireLockAsync(lockName);

            // Act
            var result = await _lockManager.ReleaseLockAsync(lockName);

            // Assert
            result.Should().BeTrue("锁应该被成功释放");
        }

        [Fact]
        public async Task AcquireLock_ShouldFail_WhenLockAlreadyHeld()
        {
            // Arrange
            var lockName = $"{_testLockName}-conflict";
            await _lockManager.AcquireLockAsync(lockName);

            // Act - 尝试再次获取同一个锁（重入锁测试）
            var result = await _lockManager.AcquireLockAsync(lockName);

            // Assert
            result.Should().BeFalse("重入锁应该失败");

            // Cleanup
            await _lockManager.ReleaseLockAsync(lockName);
        }

        [Fact]
        public async Task ReleaseLock_ShouldFail_WhenLockNotHeldByCurrentOwner()
        {
            // Arrange
            var lockName = $"{_testLockName}-not-owned";

            // Act - 尝试释放未持有的锁
            var result = await _lockManager.ReleaseLockAsync(lockName);

            // Assert
            result.Should().BeFalse("不应该能释放未持有的锁");
        }

        [Fact]
        public async Task AcquireAndRelease_MultipleSequential_ShouldSucceed()
        {
            // Arrange
            var lockName = $"{_testLockName}-sequential";

            // Act & Assert
            for (int i = 0; i < 5; i++)
            {
                var acquireResult = await _lockManager.AcquireLockAsync(lockName);
                acquireResult.Should().BeTrue($"第 {i + 1} 次获取锁应该成功");

                var releaseResult = await _lockManager.ReleaseLockAsync(lockName);
                releaseResult.Should().BeTrue($"第 {i + 1} 次释放锁应该成功");
            }
        }

        [Fact]
        public async Task AcquireLock_MultipleDifferentLocks_ShouldSucceed()
        {
            // Arrange
            var lockNames = new[]
            {
                $"{_testLockName}-multi-1",
                $"{_testLockName}-multi-2",
                $"{_testLockName}-multi-3"
            };

            try
            {
                // Act - 同时获取多个不同的锁
                foreach (var lockName in lockNames)
                {
                    var result = await _lockManager.AcquireLockAsync(lockName);
                    result.Should().BeTrue($"锁 {lockName} 应该被成功获取");
                }

                // Assert - 验证所有锁都被持有
                foreach (var lockName in lockNames)
                {
                    var blobClient = _lockManager.LockContainerClient.GetBlobClient(lockName);
                    var exists = await blobClient.ExistsAsync();
                    exists.Value.Should().BeTrue($"锁 {lockName} 应该存在");
                }
            }
            finally
            {
                // Cleanup
                foreach (var lockName in lockNames)
                {
                    await _lockManager.ReleaseLockAsync(lockName);
                }
            }
        }

        [Fact]
        public async Task AcquireLock_WithInvalidLockName_ShouldHandleGracefully()
        {
            // Arrange - 使用空字符串作为锁名
            var invalidLockName = "";

            // Act & Assert
            var act = async () => await _lockManager.AcquireLockAsync(invalidLockName);
            
            // 应该抛出异常或返回 false
            await act.Should().ThrowAsync<Exception>();
        }

        [Fact]
        public async Task GetOwnerList_ShouldReturnCurrentPartition()
        {
            // Act
            var ownerList = await _lockManager.OwnerManager.GetAvailableOwnerList();

            // Assert
            ownerList.Should().NotBeNull();
            ownerList.Should().Contain(Program.PartitionId.ToString(), "当前分区应该在 Owner 列表中");
        }
    }
}
