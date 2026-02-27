using FluentAssertions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace DistributedLock.Tests
{
    /// <summary>
    /// 一致性哈希算法测试
    /// 测试节点分配、负载均衡、节点增删等场景
    /// </summary>
    public class ConsistentHashTests
    {
        [Fact]
        public async Task Initialize_WithNodes_ShouldDistributeNodesOnHashCircle()
        {
            // Arrange
            var consistentHash = new ConsistentHash(replicationCount: 100);
            var nodes = new List<string> { "node1", "node2", "node3" };

            // Act
            await consistentHash.Initialize(nodes);

            // Assert - 验证每个节点都能被分配任务
            var task1 = await consistentHash.GetNode("task1");
            task1.Should().NotBeNullOrEmpty();
        }

        [Fact]
        public async Task GetNode_SameTask_ShouldReturnSameNode()
        {
            // Arrange
            var consistentHash = new ConsistentHash(replicationCount: 100);
            var nodes = new List<string> { "node1", "node2", "node3" };
            await consistentHash.Initialize(nodes);
            var taskName = "consistent-task";

            // Act
            var node1 = await consistentHash.GetNode(taskName);
            var node2 = await consistentHash.GetNode(taskName);
            var node3 = await consistentHash.GetNode(taskName);

            // Assert
            node1.Should().Be(node2, "相同的任务应该总是被分配到同一个节点");
            node2.Should().Be(node3, "相同的任务应该总是被分配到同一个节点");
        }

        [Fact]
        public async Task GetNode_DifferentTasks_ShouldDistributeAcrossNodes()
        {
            // Arrange
            var consistentHash = new ConsistentHash(replicationCount: 100);
            var nodes = new List<string> { "node1", "node2", "node3" };
            await consistentHash.Initialize(nodes);
            
            var tasks = Enumerable.Range(1, 100).Select(i => $"task-{i}").ToList();
            var nodeAssignments = new Dictionary<string, int>();

            // Act
            foreach (var task in tasks)
            {
                var node = await consistentHash.GetNode(task);
                if (!nodeAssignments.ContainsKey(node))
                {
                    nodeAssignments[node] = 0;
                }
                nodeAssignments[node]++;
            }

            // Assert
            nodeAssignments.Should().HaveCount(nodes.Count, "所有节点都应该被分配到任务");
            
            // 验证负载相对均衡（每个节点至少分配到 10% 的任务）
            var minTasksPerNode = tasks.Count * 0.1;
            foreach (var node in nodes)
            {
                nodeAssignments[node].Should().BeGreaterThan((int)minTasksPerNode, 
                    $"节点 {node} 应该至少分配到 {minTasksPerNode} 个任务");
            }
        }

        [Fact]
        public async Task GetNode_AfterAddingNode_ShouldMinimizeRebalancing()
        {
            // Arrange
            var consistentHash = new ConsistentHash(replicationCount: 100);
            var initialNodes = new List<string> { "node1", "node2", "node3" };
            var tasks = Enumerable.Range(1, 50).Select(i => $"task-{i}").ToList();
            
            await consistentHash.Initialize(initialNodes);
            
            var initialAssignments = new Dictionary<string, string>();
            foreach (var task in tasks)
            {
                initialAssignments[task] = await consistentHash.GetNode(task);
            }

            // Act - 添加新节点
            var newNodes = new List<string>(initialNodes) { "node4" };
            await consistentHash.Initialize(newNodes);
            
            var newAssignments = new Dictionary<string, string>();
            foreach (var task in tasks)
            {
                newAssignments[task] = await consistentHash.GetNode(task);
            }

            // Assert - 验证大部分任务没有重新分配
            var unchangedCount = tasks.Count(task => 
                initialAssignments[task] == newAssignments[task]);
            
            var unchangedPercentage = (double)unchangedCount / tasks.Count;
            unchangedPercentage.Should().BeGreaterThan(0.6, 
                "添加节点后，至少 60% 的任务应该保持在原节点");
        }

        [Fact]
        public async Task GetNode_AfterRemovingNode_ShouldRedistributeOnlyAffectedTasks()
        {
            // Arrange
            var consistentHash = new ConsistentHash(replicationCount: 100);
            var initialNodes = new List<string> { "node1", "node2", "node3", "node4" };
            var tasks = Enumerable.Range(1, 50).Select(i => $"task-{i}").ToList();
            
            await consistentHash.Initialize(initialNodes);
            
            var initialAssignments = new Dictionary<string, string>();
            foreach (var task in tasks)
            {
                initialAssignments[task] = await consistentHash.GetNode(task);
            }

            // Act - 移除一个节点
            var newNodes = new List<string> { "node1", "node2", "node3" };
            await consistentHash.Initialize(newNodes);
            
            var newAssignments = new Dictionary<string, string>();
            foreach (var task in tasks)
            {
                newAssignments[task] = await consistentHash.GetNode(task);
            }

            // Assert
            // 1. 所有任务都应该被分配到剩余的节点
            foreach (var assignment in newAssignments.Values)
            {
                newNodes.Should().Contain(assignment);
            }
            
            // 2. 未被移除节点的任务应该保持不变
            var unchangedFromRemainingNodes = tasks
                .Where(task => newNodes.Contains(initialAssignments[task]))
                .Count(task => initialAssignments[task] == newAssignments[task]);
            
            var totalTasksOnRemainingNodes = tasks
                .Count(task => newNodes.Contains(initialAssignments[task]));
            
            if (totalTasksOnRemainingNodes > 0)
            {
                var percentageUnchanged = (double)unchangedFromRemainingNodes / totalTasksOnRemainingNodes;
                percentageUnchanged.Should().BeGreaterThan(0.9, 
                    "在剩余节点上的任务应该大部分保持不变");
            }
        }

        [Fact]
        public async Task GetNode_WithSingleNode_ShouldReturnThatNode()
        {
            // Arrange
            var consistentHash = new ConsistentHash(replicationCount: 100);
            var nodes = new List<string> { "single-node" };
            await consistentHash.Initialize(nodes);

            // Act
            var task1 = await consistentHash.GetNode("task1");
            var task2 = await consistentHash.GetNode("task2");
            var task3 = await consistentHash.GetNode("task3");

            // Assert
            task1.Should().Be("single-node");
            task2.Should().Be("single-node");
            task3.Should().Be("single-node");
        }

        [Fact]
        public async Task GetNode_WithEmptyNodeList_ShouldReturnDefault()
        {
            // Arrange
            var consistentHash = new ConsistentHash(replicationCount: 100);
            await consistentHash.Initialize(new List<string>());

            // Act
            var node = await consistentHash.GetNode("task1");

            // Assert
            node.Should().BeNull("没有节点时应该返回 null");
        }

        [Fact]
        public async Task Initialize_CalledMultipleTimes_ShouldReinitialize()
        {
            // Arrange
            var consistentHash = new ConsistentHash(replicationCount: 100);
            var nodes1 = new List<string> { "node1", "node2" };
            var nodes2 = new List<string> { "nodeA", "nodeB" };

            // Act
            await consistentHash.Initialize(nodes1);
            var task1Before = await consistentHash.GetNode("task1");
            
            await consistentHash.Initialize(nodes2);
            var task1After = await consistentHash.GetNode("task1");

            // Assert
            nodes1.Should().Contain(task1Before, "第一次初始化后应该返回 nodes1 中的节点");
            nodes2.Should().Contain(task1After, "第二次初始化后应该返回 nodes2 中的节点");
        }

        [Fact]
        public async Task GetNode_WithDifferentReplicationCounts_ShouldAffectDistribution()
        {
            // Arrange
            var tasks = Enumerable.Range(1, 100).Select(i => $"task-{i}").ToList();
            var nodes = new List<string> { "node1", "node2", "node3" };

            var lowReplicationHash = new ConsistentHash(replicationCount: 10);
            var highReplicationHash = new ConsistentHash(replicationCount: 200);

            await lowReplicationHash.Initialize(nodes);
            await highReplicationHash.Initialize(nodes);

            // Act
            var lowRepDistribution = new Dictionary<string, int>();
            var highRepDistribution = new Dictionary<string, int>();

            foreach (var task in tasks)
            {
                var nodeLow = await lowReplicationHash.GetNode(task);
                var nodeHigh = await highReplicationHash.GetNode(task);

                lowRepDistribution[nodeLow] = lowRepDistribution.GetValueOrDefault(nodeLow) + 1;
                highRepDistribution[nodeHigh] = highRepDistribution.GetValueOrDefault(nodeHigh) + 1;
            }

            // Assert - 高复制因子应该有更均衡的分布
            var lowStdDev = CalculateStandardDeviation(lowRepDistribution.Values);
            var highStdDev = CalculateStandardDeviation(highRepDistribution.Values);

            highStdDev.Should().BeLessThan(lowStdDev, 
                "高复制因子应该导致更均衡的分布（更小的标准差）");
        }

        private double CalculateStandardDeviation(IEnumerable<int> values)
        {
            var valueList = values.ToList();
            var avg = valueList.Average();
            var sumOfSquares = valueList.Sum(v => Math.Pow(v - avg, 2));
            return Math.Sqrt(sumOfSquares / valueList.Count);
        }
    }
}
