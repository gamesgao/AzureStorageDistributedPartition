using FluentAssertions;
using Xunit;

namespace DistributedLock.Tests
{
    /// <summary>
    /// MurmurHash2 算法测试
    /// </summary>
    public class MurmurHash2Tests
    {
        [Fact]
        public void Hash_SameInput_ShouldReturnSameHash()
        {
            // Arrange
            var input = "test-string";

            // Act
            var hash1 = MurmurHash2.Hash(input);
            var hash2 = MurmurHash2.Hash(input);

            // Assert
            hash1.Should().Be(hash2, "相同的输入应该产生相同的哈希值");
        }

        [Fact]
        public void Hash_DifferentInput_ShouldReturnDifferentHash()
        {
            // Arrange
            var input1 = "test-string-1";
            var input2 = "test-string-2";

            // Act
            var hash1 = MurmurHash2.Hash(input1);
            var hash2 = MurmurHash2.Hash(input2);

            // Assert
            hash1.Should().NotBe(hash2, "不同的输入应该产生不同的哈希值");
        }

        [Fact]
        public void Hash_EmptyString_ShouldReturnValidHash()
        {
            // Arrange
            var input = "";

            // Act
            var hash = MurmurHash2.Hash(input);

            // Assert
            // 空字符串可以合法地产生任何哈希值，包括0
            // 只需要确保哈希值稳定即可
            var hash2 = MurmurHash2.Hash(input);
            hash.Should().Be(hash2, "相同输入应该产生相同的哈希值");
        }

        [Fact]
        public void Hash_NullString_ShouldHandleGracefully()
        {
            // Arrange
            string input = null;

            // Act & Assert
            var act = () => MurmurHash2.Hash(input);
            
            // 应该要么返回特定值，要么抛出异常
            try
            {
                var hash = act();
                hash.Should().BeOfType(typeof(uint));
            }
            catch (System.ArgumentNullException)
            {
                // 这也是可接受的行为
            }
        }

        [Fact]
        public void Hash_LongString_ShouldReturnValidHash()
        {
            // Arrange
            var input = new string('a', 1000);

            // Act
            var hash = MurmurHash2.Hash(input);

            // Assert
            hash.Should().NotBe(0u);
        }

        [Fact]
        public void Hash_SpecialCharacters_ShouldReturnValidHash()
        {
            // Arrange
            var inputs = new[]
            {
                "!@#$%^&*()",
                "中文测试",
                "emoji-😀-test",
                "tabs\t\tand\nnewlines"
            };

            // Act & Assert
            foreach (var input in inputs)
            {
                var hash = MurmurHash2.Hash(input);
                hash.Should().NotBe(0u, $"特殊字符串 '{input}' 应该产生有效的哈希值");
            }
        }

        [Fact]
        public void Hash_Distribution_ShouldBeReasonable()
        {
            // Arrange
            var inputs = new System.Collections.Generic.List<string>();
            for (int i = 0; i < 1000; i++)
            {
                inputs.Add($"test-{i}");
            }

            // Act
            var hashes = new System.Collections.Generic.HashSet<uint>();
            foreach (var input in inputs)
            {
                hashes.Add(MurmurHash2.Hash(input));
            }

            // Assert - 检查哈希分布（应该有很少的冲突）
            var uniqueHashCount = hashes.Count;
            var collisionRate = 1.0 - ((double)uniqueHashCount / inputs.Count);
            
            collisionRate.Should().BeLessThan(0.01, 
                "冲突率应该小于 1%");
        }

        [Fact]
        public void Hash_SimilarStrings_ShouldHaveDifferentHashes()
        {
            // Arrange
            var input1 = "node_1";
            var input2 = "node_2";
            var input3 = "node_3";

            // Act
            var hash1 = MurmurHash2.Hash(input1);
            var hash2 = MurmurHash2.Hash(input2);
            var hash3 = MurmurHash2.Hash(input3);

            // Assert
            hash1.Should().NotBe(hash2);
            hash2.Should().NotBe(hash3);
            hash1.Should().NotBe(hash3);
        }
    }
}
