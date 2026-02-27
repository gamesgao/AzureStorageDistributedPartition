using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DistributedLock
{
    public static class LockManager
    {
        public static int MigrationOperationSharedLockMaxCount { get; set; } = 10000;

        private class TaskNode : Task<bool>
        {
            public TaskNode? Prev { get; set; }

            public TaskNode? Next { get; set; }

            public Lock Lock { get; set; }

            public TaskNode(Lock l) : base(() => true)
            {
                this.Lock = l;
            }
        }

        private static readonly object LockRoot = new object();
        private static readonly Task<bool> LockAcquiredTask = Task.FromResult(true);

        private static Dictionary<Tuple<LockResourceType, string>, List<Lock>> globalLockList = new Dictionary<Tuple<LockResourceType, string>, List<Lock>>();
        private static Dictionary<Tuple<LockResourceType, string>, TaskNode> globalLockTaskHead = new Dictionary<Tuple<LockResourceType, string>, TaskNode>();
        private static Dictionary<Tuple<LockResourceType, string>, TaskNode> globalLockTaskTail = new Dictionary<Tuple<LockResourceType, string>, TaskNode>();

        /// <summary>
        /// Try to acquire lock, it will return immediately no matter the lock is acquired or not.
        /// </summary>
        /// <param name="l">Lock to acquire</param>
        /// <returns>Return true if lock is acquired</returns>
        public static bool TryLock(Lock l)
        {
            var key = Tuple.Create(l.LockResourceType, l.Name.ToLowerInvariant());
            lock (LockRoot)
            {
                if (!globalLockList.TryGetValue(key, out List<Lock>? currentLockList))
                {
                    currentLockList = new List<Lock>();
                }

                // Try Lock Sync Part: Fair Lock: FIFO
                globalLockTaskHead.TryGetValue(key, out TaskNode? taskHead);
                if (taskHead == null)
                {
                    if (LockManager.ValidateAddingLock(currentLockList, l))
                    {
                        currentLockList.Add(l);
                        globalLockList[key] = currentLockList;
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>
        /// Try to acquire lock, it will return a task which will complete if the lock is acquired or timeout
        /// </summary>
        /// <param name="l">Lock to acquire</param>
        /// <param name="millisecondsTimeout">Timeout in Milliseconds</param>
        /// <returns>return true if lock is acquired</returns>
        public static Task<bool> TryLockAsync(Lock l, int millisecondsTimeout = -1)
        {
            var key = Tuple.Create(l.LockResourceType, l.Name.ToLowerInvariant());
            lock (LockRoot)
            {
                if (!globalLockList.TryGetValue(key, out List<Lock>? currentLockList))
                {
                    currentLockList = new List<Lock>();
                }

                // Try Lock Sync Part: Fair Lock: FIFO
                globalLockTaskHead.TryGetValue(key, out TaskNode? taskHead);
                if (taskHead == null)
                {
                    if (LockManager.ValidateAddingLock(currentLockList, l))
                    {
                        currentLockList.Add(l);
                        globalLockList[key] = currentLockList;
                        return LockAcquiredTask;
                    }
                }

                // Try Lock Async Part
                TaskNode taskNode = new TaskNode(l);
                AddAsyncWaiter(taskNode);
                return (millisecondsTimeout < 0) ? taskNode : WaitUntilCountOrTimeoutAsync(taskNode, millisecondsTimeout);
            }
        }

        /// <summary>
        /// Try to release lock, it will also notify the awaiting task in queue to process
        /// </summary>
        /// <param name="l">Lock to acquire</param>
        /// <returns>Success if the lock have been acquired</returns>
        public static bool TryUnlock(Lock l)
        {
            var key = Tuple.Create(l.LockResourceType, l.Name.ToLowerInvariant());
            lock (LockRoot)
            {
                // Try unlock before lock
                if (!globalLockList.TryGetValue(key, out List<Lock>? currentLockList))
                {
                    return false;
                }

                var existingLock = currentLockList.Find(currentLock =>
                    currentLock.LockAcquireType == l.LockAcquireType &&
                    currentLock.LockResourceType == l.LockResourceType &&
                    string.Equals(currentLock.Name, l.Name, StringComparison.InvariantCultureIgnoreCase) &&
                    currentLock.ActivityId == l.ActivityId);

                // Try unlock before lock
                if (existingLock == null)
                {
                    return false;
                }

                // Unlock
                currentLockList.Remove(existingLock);
                globalLockList[key] = currentLockList;

                // Notify any pending task to going forward one by one
                NotifyAsyncWaiter(key);

                return true;
            }
        }

        public static List<Lock> GetLocksCopy(Lock l)
        {
            var key = Tuple.Create(l.LockResourceType, l.Name.ToLowerInvariant());
            lock (LockRoot)
            {
                if (!globalLockList.TryGetValue(key, out List<Lock>? locks))
                {
                    locks = new List<Lock>();
                }

                return locks.ToList();
            }
        }

        public static int GetLockCount(Lock l)
        {
            return GetLocksCopy(l).Count;
        }

        private static bool ValidateAddingLock(IReadOnlyList<Lock> currentLockList, Lock l)
        {
            switch (l.LockAcquireType)
            {
                case LockAcquireType.Exclusive:
                    return LockManager.ValidateAddingExclusiveLock(currentLockList, l);
                case LockAcquireType.Shared:
                    return LockManager.ValidateAddingSharedLock(currentLockList, l);
            }

            // Should never happen
            throw new InvalidOperationException($"Unknown lock acquire type: {l.LockAcquireType}");
        }

        // Define the behavior of exclusive lock
        private static bool ValidateAddingExclusiveLock(IReadOnlyList<Lock> currentLockList, Lock l)
        {
            // Should never happen
            if (l.LockAcquireType != LockAcquireType.Exclusive)
            {
                throw new InvalidOperationException($"Failed while validating adding exclusive lock");
            }

            if (currentLockList.Any())
            {
                return false;
            }

            return true;
        }

        // Define the behavior of shared lock
        private static bool ValidateAddingSharedLock(IReadOnlyList<Lock> currentLockList, Lock l)
        {
            // Should never happen
            if (l.LockAcquireType != LockAcquireType.Shared)
            {
                throw new InvalidOperationException($"Failed while validating adding shared lock");
            }

            // Cannot add shared lock if there is exclusive lock
            if (currentLockList.Any(currentLock => currentLock.LockAcquireType == LockAcquireType.Exclusive))
            {
                return false;
            }

            // Cannot add shared lock if exceeding threshold
            int? threshold = LockManager.GetSharedLockThreshold(l.LockResourceType, l.Name);
            if (threshold != null &&
                currentLockList.Append(l).Count() > threshold)
            {
                return false;
            }

            return true;
        }

        // Notify AsyncWaiter Linked List when unlock or timeout
        private static void NotifyAsyncWaiter(Tuple<LockResourceType, string> key)
        {
            lock (LockRoot)
            {
                if (!globalLockList.TryGetValue(key, out List<Lock>? currentLockList))
                {
                    currentLockList = new List<Lock>();
                }

                do
                {
                    globalLockTaskHead.TryGetValue(key, out TaskNode? taskHead);
                    if (taskHead == null ||
                        !LockManager.ValidateAddingLock(currentLockList, taskHead.Lock))
                    {
                        break;
                    }

                    RemoveAsyncWaiter(taskHead);
                    taskHead.Start();
                    currentLockList.Add(taskHead.Lock);
                }
                while (true);

                globalLockList[key] = currentLockList;
            }
        }

        // Add TaskNode to AsyncWaiter Linked List
        private static void AddAsyncWaiter(TaskNode taskNode)
        {
            var key = Tuple.Create(taskNode.Lock.LockResourceType, taskNode.Lock.Name.ToLowerInvariant());
            globalLockTaskHead.TryGetValue(key, out TaskNode? taskHead);
            globalLockTaskTail.TryGetValue(key, out TaskNode? taskTail);
            if (taskHead == null || taskTail == null)
            {
                globalLockTaskHead[key] = taskNode;
                globalLockTaskTail[key] = taskNode;
            }
            else
            {
                taskTail.Next = taskNode;
                taskNode.Prev = taskTail;
                globalLockTaskTail[key] = taskNode;
            }
        }

        // Remove TaskNode to AsyncWaiter Linked List
        private static bool RemoveAsyncWaiter(TaskNode taskNode)
        {
            var key = Tuple.Create(taskNode.Lock.LockResourceType, taskNode.Lock.Name.ToLowerInvariant());

            if (taskNode.Next != null)
            {
                taskNode.Next.Prev = taskNode.Prev;
            }

            if (taskNode.Prev != null)
            {
                taskNode.Prev.Next = taskNode.Next;
            }

            globalLockTaskHead.TryGetValue(key, out TaskNode? taskHead);
            globalLockTaskTail.TryGetValue(key, out TaskNode? taskTail);
            if (taskHead == taskNode)
            {
                globalLockTaskHead[key] = taskNode.Next!;
            }

            if (taskTail == taskNode)
            {
                globalLockTaskTail[key] = taskNode.Prev!;
            }

            bool stillInQueue = taskHead == taskNode || taskNode.Prev != null;
            taskNode.Next = null!;
            taskNode.Prev = null!;
            return stillInQueue;
        }

        // Wrapper Task for timeout
        private static async Task<bool> WaitUntilCountOrTimeoutAsync(TaskNode taskNode, int millisecondsTimeout)
        {
            Task<Task> task = Task.WhenAny(taskNode, Task.Delay(millisecondsTimeout));
            if (taskNode == await task.ConfigureAwait(false))
            {
                return true;
            }

            var key = Tuple.Create(taskNode.Lock.LockResourceType, taskNode.Lock.Name.ToLowerInvariant());
            lock (LockRoot)
            {
                globalLockTaskHead.TryGetValue(key, out TaskNode? taskHead);
                bool isTaskHead = taskNode == taskHead;
                if (RemoveAsyncWaiter(taskNode))
                {
                    if (isTaskHead)
                    {
                        // Notify any pending task to going forward one by one
                        NotifyAsyncWaiter(key);
                    }

                    return false;
                }
            }

            return await taskNode.ConfigureAwait(false);
        }

        private static int? GetSharedLockThreshold(LockResourceType lockResourceType, string name)
        {
            switch (lockResourceType)
            {
                case LockResourceType.Cache:
                    return null;
                default:
                    return 50;
            }
        }
    }
}
