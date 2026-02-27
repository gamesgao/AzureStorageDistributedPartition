using System;

namespace DistributedLock
{
    public class Lock
    {
        public Lock(
            LockResourceType lockResourceType,
            string name,
            LockAcquireType lockAcquireType,
            Guid activityId)
        {
            this.LockResourceType = lockResourceType;
            this.LockAcquireType = lockAcquireType;
            this.ActivityId = activityId;
            this.Name = name;
            this.LockAcquireTime = DateTime.UtcNow;
        }

        public LockResourceType LockResourceType { get; set; }

        public string Name { get; set; }

        public LockAcquireType LockAcquireType { get; set; }

        public Guid ActivityId { get; set; }

        public DateTime LockAcquireTime { get; set; }

        public override string ToString() => $"{this.Id}";

        private string Id => $"{this.LockResourceType}/{this.Name}/{this.LockAcquireType}/{this.ActivityId}";
    }
}
