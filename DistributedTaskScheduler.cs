using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DistributedLock
{
    public class DistributedTaskScheduler
    {
        public ConsistentHash ConsistentHash { get; set; }

        public OwnerManager OwnerManager { get; set; }

        public DistributedTaskScheduler(OwnerManager ownerManager)
        {
            this.OwnerManager = ownerManager;
            this.ConsistentHash = new ConsistentHash();
        }

        public async Task<bool> IsOwner(string taskName)
        {
            var ownerList = await this.OwnerManager.GetAvailableOwnerList();
            Console.WriteLine($"Getting Owner List for Task {taskName} : {string.Join(",", ownerList)}");

            await this.ConsistentHash.Initialize(ownerList);
            var assignedOwner = await this.ConsistentHash.GetNode(taskName);

            Console.WriteLine($"The Owner for Task {taskName} is {assignedOwner}, and this node is {Program.PartitionId}");

            return assignedOwner == Program.PartitionId.ToString();
        }
    }
}
