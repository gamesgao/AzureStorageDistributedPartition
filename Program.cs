using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace DistributedLock
{
    public class Program
    {
        public static Guid PartitionId = Guid.NewGuid();

        public static async Task Main(string[] args)
        {
            var accountAccess = new StorageAccountAccess("UseDevelopmentStorage=true;");

            var lockNameList = new List<string>
            {
                "lockName1",
                "lockName2",
                "lockName3"
            };


            var ownerManager = new OwnerManager(accountAccess);
            var lockManager = new DistributedLockManager(accountAccess, ownerManager);
            var taskManager = new DistributedTaskScheduler(ownerManager);
            Stopwatch stopwatch = Stopwatch.StartNew();

            foreach (var lockName in lockNameList)
            {
                stopwatch.Restart();
                bool result = await lockManager.AcquireLockAsync(lockName);
                Console.WriteLine($"Lock acquired for {lockName} result: {result}, Time: {stopwatch.Elapsed}");

                stopwatch.Restart();
                result = await lockManager.ReleaseLockAsync(lockName);
                Console.WriteLine($"Lock released for {lockName} result: {result}, Time: {stopwatch.Elapsed}");

                stopwatch.Restart();
                result = await lockManager.AcquireLockAsync(lockName);
                Console.WriteLine($"Lock acquired for {lockName} result: {result}, Time: {stopwatch.Elapsed}");
            }

            stopwatch.Restart();
            var ownerList = await lockManager.OwnerManager.GetAvailableOwnerList();
            stopwatch.Stop();

            foreach (var owner in ownerList)
            {
                Console.WriteLine($"Owner: {owner}, Time: {stopwatch.Elapsed}");
            }

            Console.ReadKey();

            var taskNameList = new List<string>
            {
                "taskName1",
                "taskName2",
                "taskName3"
            };

            var source = new CancellationTokenSource();

            while(true)
            {
                var taskList = new List<Task>();
                foreach (var taskName in taskNameList)
                {
                    Console.WriteLine($"Starting Task {taskName}");

                    var task = Task.Factory.StartNew(() => WorkerProc(taskManager, lockManager, taskName, source.Token));
                    taskList.Add(task);
                }

                Console.ReadKey();
            }
        }

        public static async Task WorkerProc(DistributedTaskScheduler taskManager, DistributedLockManager lockManager, string taskName, CancellationToken cancellationToken)
        {
            try
            {
                Console.WriteLine($"Starting Task {taskName}");

                bool lockAcquired = false;

                Console.WriteLine($"Checking Task {taskName} Owner");
                if (await taskManager.IsOwner(taskName))
                {
                    lockAcquired = await lockManager.AcquireLockAsync(taskName);
                }

                if (!lockAcquired)
                {
                    Console.WriteLine($"Task {taskName} cannot get lock, exiting..");
                    return;
                }

                try
                {
                    while (true)
                    {
                        if (cancellationToken.IsCancellationRequested)
                        {
                            break;
                        }

                        if (!await taskManager.IsOwner(taskName))
                        {
                            break;
                        }

                        Console.WriteLine($"{Program.PartitionId} is handling this task {taskName}");
                        await Task.Delay(1000 * 10);
                    }
                }
                finally
                {
                    await lockManager.ReleaseLockAsync(taskName);
                }
            }
            catch (Exception e)
            {
                Console.WriteLine($"Task {taskName} throw exception {e}");

            }
        }
    }
}
