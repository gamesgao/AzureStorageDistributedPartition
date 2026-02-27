using FluentAssertions;
using System;
using System.Threading.Tasks;
using Xunit;

namespace DistributedLock.Tests
{
    /// <summary>
    /// 分布式任务调度器测试
    /// 测试任务分配、Owner 判断等场景
    /// </summary>
    public class DistributedTaskSchedulerTests : IAsyncLifetime
    {
        private StorageAccountAccess _storageAccountAccess;
        private OwnerManager _ownerManager;
        private DistributedTaskScheduler _taskScheduler;

        public async Task InitializeAsync()
        {
            _storageAccountAccess = new StorageAccountAccess("UseDevelopmentStorage=true;");
            _ownerManager = new OwnerManager(_storageAccountAccess);
            _taskScheduler = new DistributedTaskScheduler(_ownerManager);
            
            // 等待 Owner 注册
            await Task.Delay(100);
        }

        public Task DisposeAsync()
        {
            return Task.CompletedTask;
        }

        [Fact]
        public async Task IsOwner_WithRegisteredOwner_ShouldReturnTrueForAssignedTasks()
        {
            // Arrange
            var taskName = $"test-task-{Guid.NewGuid()}";

            // Act
            var isOwner = await _taskScheduler.IsOwner(taskName);

            // Assert - 在单节点场景下，当前节点应该是所有任务的 Owner
            isOwner.Should().BeTrue("在单节点环境中，当前节点应该是任务的 Owner");
        }

        [Fact]
        public async Task IsOwner_SameTask_ShouldReturnConsistentResult()
        {
            // Arrange
            var taskName = $"consistent-task-{Guid.NewGuid()}";

            // Act
            var isOwner1 = await _taskScheduler.IsOwner(taskName);
            var isOwner2 = await _taskScheduler.IsOwner(taskName);
            var isOwner3 = await _taskScheduler.IsOwner(taskName);

            // Assert
            isOwner1.Should().Be(isOwner2, "相同任务的 Owner 判断应该一致");
            isOwner2.Should().Be(isOwner3, "相同任务的 Owner 判断应该一致");
        }

        [Fact]
        public async Task IsOwner_MultipleTasks_ShouldDistribute()
        {
            // Arrange
            var tasks = new[]
            {
                $"task-1-{Guid.NewGuid()}",
                $"task-2-{Guid.NewGuid()}",
                $"task-3-{Guid.NewGuid()}",
                $"task-4-{Guid.NewGuid()}",
                $"task-5-{Guid.NewGuid()}"
            };

            // Act
            var ownershipResults = new System.Collections.Generic.List<(string Task, bool IsOwner)>();
            foreach (var task in tasks)
            {
                var isOwner = await _taskScheduler.IsOwner(task);
                ownershipResults.Add((task, isOwner));
            }

            // Assert - 在单节点场景下，所有任务都应该被分配给当前节点
            ownershipResults.Should().OnlyContain(r => r.IsOwner, 
                "在单节点环境中，所有任务都应该被分配给当前节点");
        }

        [Fact]
        public async Task ConsistentHash_ShouldBeInitialized()
        {
            // Arrange & Act
            var consistentHash = _taskScheduler.ConsistentHash;

            // Assert
            consistentHash.Should().NotBeNull("ConsistentHash 应该被初始化");
        }

        [Fact]
        public async Task GetAvailableOwnerList_ShouldIncludeCurrentPartition()
        {
            // Act
            var ownerList = await _taskScheduler.OwnerManager.GetAvailableOwnerList();

            // Assert
            ownerList.Should().NotBeNull();
            ownerList.Should().NotBeEmpty("应该至少有一个 Owner");
            ownerList.Should().Contain(Program.PartitionId.ToString(), 
                "Owner 列表应该包含当前分区");
        }
    }
}
