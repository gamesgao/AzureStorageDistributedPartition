using FluentAssertions;
using System;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace DistributedLock.Tests
{
    /// <summary>
    /// Owner 管理器测试
    /// 测试 Owner 注册、过期检测、列表获取等功能
    /// </summary>
    public class OwnerManagerTests : IAsyncLifetime
    {
        private StorageAccountAccess _storageAccountAccess;
        private OwnerManager _ownerManager;

        public async Task InitializeAsync()
        {
            _storageAccountAccess = new StorageAccountAccess("UseDevelopmentStorage=true;");
            _ownerManager = new OwnerManager(_storageAccountAccess);
            
            // 等待 Owner 自动注册
            await Task.Delay(200);
        }

        public Task DisposeAsync()
        {
            return Task.CompletedTask;
        }

        [Fact]
        public async Task OwnerClient_ShouldBeCreatedWithCurrentPartitionId()
        {
            // Assert
            _ownerManager.OwnerClient.Should().NotBeNull();
            _ownerManager.OwnerClient.Name.Should().Be(Program.PartitionId.ToString());
        }

        [Fact]
        public async Task GetAvailableOwnerList_ShouldIncludeCurrentOwner()
        {
            // Act
            var ownerList = await _ownerManager.GetAvailableOwnerList();

            // Assert
            ownerList.Should().NotBeNull();
            ownerList.Should().NotBeEmpty("应该至少包含当前 Owner");
            ownerList.Should().Contain(Program.PartitionId.ToString(), 
                "应该包含当前分区的 PartitionId");
        }

        [Fact]
        public async Task GetAvailableOwnerList_ShouldOnlyReturnNonExpiredOwners()
        {
            // Arrange - 等待足够长的时间确保 Owner 刷新
            await Task.Delay(1000);

            // Act
            var ownerList = await _ownerManager.GetAvailableOwnerList();

            // Assert
            foreach (var ownerId in ownerList)
            {
                var isExpired = await _ownerManager.IsOwnerExpired(ownerId);
                isExpired.Should().BeFalse($"返回的 Owner {ownerId} 不应该过期");
            }
        }

        [Fact]
        public async Task IsOwnerExpired_WithCurrentOwner_ShouldReturnFalse()
        {
            // Act
            var isExpired = await _ownerManager.IsOwnerExpired(Program.PartitionId.ToString());

            // Assert
            isExpired.Should().BeFalse("当前 Owner 不应该被判定为过期");
        }

        [Fact]
        public async Task IsOwnerExpired_WithNonExistentOwner_ShouldReturnTrue()
        {
            // Arrange
            var nonExistentOwnerId = Guid.NewGuid().ToString();

            // Act
            var isExpired = await _ownerManager.IsOwnerExpired(nonExistentOwnerId);

            // Assert
            isExpired.Should().BeTrue("不存在的 Owner 应该被判定为过期");
        }

        [Fact]
        public async Task OwnerRefresh_ShouldKeepOwnerAlive()
        {
            // Arrange - 等待多个刷新周期
            await Task.Delay(6000); // 等待至少一个刷新周期（5秒）

            // Act
            var ownerList = await _ownerManager.GetAvailableOwnerList();

            // Assert
            ownerList.Should().Contain(Program.PartitionId.ToString(), 
                "Owner 应该通过定期刷新保持活跃");
        }

        [Fact]
        public async Task OwnerCache_ShouldBeInitialized()
        {
            // Assert
            _ownerManager.OwnerCache.Should().NotBeNull("OwnerCache 应该被初始化");
        }

        [Fact]
        public async Task OwnerListCache_ShouldBeInitialized()
        {
            // Assert
            _ownerManager.OwnerListCache.Should().NotBeNull("OwnerListCache 应该被初始化");
        }

        [Fact]
        public async Task OwnerContainerClient_ShouldBeCreated()
        {
            // Assert
            _ownerManager.OwnerContainerClient.Should().NotBeNull();
            _ownerManager.OwnerContainerClient.Name.Should().Be("owner");
        }

        [Fact]
        public async Task GetAvailableOwnerList_CalledMultipleTimes_ShouldUseCaching()
        {
            // Act - 快速连续调用多次
            var list1 = await _ownerManager.GetAvailableOwnerList();
            var list2 = await _ownerManager.GetAvailableOwnerList();
            var list3 = await _ownerManager.GetAvailableOwnerList();

            // Assert - 结果应该一致（因为使用了缓存）
            list1.Should().BeEquivalentTo(list2, "缓存应该返回相同的结果");
            list2.Should().BeEquivalentTo(list3, "缓存应该返回相同的结果");
        }

        [Fact]
        public async Task OwnerBlob_ShouldExistInStorage()
        {
            // Arrange - 确保 Owner 已注册
            await Task.Delay(1000);

            // Act
            var blobClient = _ownerManager.OwnerClient;
            var exists = await blobClient.ExistsAsync();

            // Assert
            exists.Value.Should().BeTrue("Owner Blob 应该在存储中存在");
        }

        [Fact]
        public async Task OwnerBlob_ShouldHaveExpireTimeMetadata()
        {
            // Arrange - 确保 Owner 已注册
            await Task.Delay(1000);

            // Act
            var blobClient = _ownerManager.OwnerClient;
            var properties = await blobClient.GetPropertiesAsync();
            var ownerRecord = new OwnerRecord(properties.Value.Metadata);

            // Assert
            ownerRecord.ExpireTime.Should().BeAfter(DateTimeOffset.UtcNow, 
                "ExpireTime 应该在未来");
        }
    }
}
