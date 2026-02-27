using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DistributedLock
{
    public abstract class ConsistentHash<NodeType, TaskType>
    {
        private SortedDictionary<uint, NodeType> HashCircle { get; }

        private int ReplicationCount { get; }

        private Guid ConsistentHashId { get; }

        public ConsistentHash(int replicationCount = 100)
        {
            this.HashCircle = new SortedDictionary<uint, NodeType>();
            this.ReplicationCount = replicationCount;
            this.ConsistentHashId = Guid.NewGuid();
        }

        protected abstract uint GetHash(NodeType key, int replication);
        protected abstract uint GetHash(TaskType key);

        public async Task Initialize(IEnumerable<NodeType> nodeList)
        {
            Lock @lock = new Lock(LockResourceType.Cache, this.ConsistentHashId.ToString(), LockAcquireType.Exclusive, Guid.NewGuid());
            await LockManager.TryLockAsync(@lock);

            try
            {
                this.HashCircle.Clear();

                foreach (var node in nodeList)
                {
                    for (int i = 0; i < this.ReplicationCount; i++)
                    {
                        uint hash = this.GetHash(node, i);
                        this.HashCircle[hash] = node;
                    }
                }
            }
            finally
            {
                LockManager.TryUnlock(@lock);
            }
        }

        public async Task<NodeType> GetNode(TaskType task)
        {
            Lock @lock = new Lock(LockResourceType.Cache, this.ConsistentHashId.ToString(), LockAcquireType.Shared, Guid.NewGuid());
            await LockManager.TryLockAsync(@lock);

            try
            {
                uint hash = this.GetHash(task);
                if (this.HashCircle.ContainsKey(hash))
                {
                    return this.HashCircle[hash];
                }

                KeyValuePair<uint, NodeType> node = this.HashCircle.FirstOrDefault(kvp => kvp.Key >= hash);
                if (node.Equals(default(KeyValuePair<uint, NodeType>)))
                {
                    node = this.HashCircle.FirstOrDefault();
                }

                return node.Value;
            }
            finally
            {
                LockManager.TryUnlock(@lock);
            }
        }
    }

    public class ConsistentHash : ConsistentHash<string, string>
    {
        public ConsistentHash(int replicationCount = 100) : base(replicationCount)
        {
        }

        protected override uint GetHash(string key, int replication)
        {
            return MurmurHash2.Hash($"{key}_Replica_{replication}");
        }

        protected override uint GetHash(string key)
        {
            return MurmurHash2.Hash($"{key}");
        }
    }
}
