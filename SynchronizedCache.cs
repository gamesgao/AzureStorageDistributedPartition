using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Caching;
using System.Text;
using System.Threading.Tasks;

namespace DistributedLock
{
    public class SynchronizedCache<T> : IDisposable where T : class
    {
        private Guid CacheId { get; }

        private MemoryCache Cache { get; }

        public virtual Func<string, Task<T?>> DefaultValueFactory => (key) => Task.FromResult(default(T));

        public TimeSpan? ExpireAfter { get; set; }

        public event EventHandler<CacheUpdatedEventArgs<T>>? OnCacheUpdated;

        public SynchronizedCache(string name)
        {
            this.CacheId = Guid.NewGuid();
            this.Cache = new MemoryCache(name);
        }

        public async Task<T?> UpdateAsync(
            string key,
            Func<string, Task<T?>>? valueFactory = null)
        {
            T? result = null;
            bool cacheUpdated = false;

            Lock @lock = new Lock(LockResourceType.Cache, this.GetCacheKeyLockName(key), LockAcquireType.Exclusive, Guid.NewGuid());
            await LockManager.TryLockAsync(@lock);
            try
            {
                result = await this.TryGetValueFromValueFactory(key, valueFactory);
                if (result != null)
                {
                    Console.WriteLine($"{this.GetType().Name} updated cache for key:{key}");
                    this.Cache.Set(key, result, this.GetCacheItemPolicy());
                    cacheUpdated = true;
                }
            }
            finally
            {
                LockManager.TryUnlock(@lock);
            }

            if (cacheUpdated)
            {
                _ = Task.Run(() => this.OnCacheUpdated?.Invoke(this, new CacheUpdatedEventArgs<T>(key, result)));
            }

            return result;
        }

        public async Task<T?> GetOrUpdateAsync(
            string key,
            Func<string, Task<T?>>? valueFactory = null)
        {
            bool cacheUpdated = false;

            T? result = this.Cache.Get(key) as T;
            if (result == null)
            {
                Lock @lock = new Lock(LockResourceType.Cache, this.GetCacheKeyLockName(key), LockAcquireType.Exclusive, Guid.NewGuid());
                await LockManager.TryLockAsync(@lock);
                try
                {
                    result = this.Cache.Get(key) as T;
                    if (result == null)
                    {
                        result = await this.TryGetValueFromValueFactory(key, valueFactory);
                        if (result != null)
                        {
                            Console.WriteLine($"{this.GetType().Name} updated cache for key:{key}");
                            this.Cache.Set(key, result, this.GetCacheItemPolicy());
                            cacheUpdated = true;
                        }
                    }
                    else
                    {
                        Console.WriteLine($"{this.GetType().Name} cache hit for key:{key}");
                    }
                }
                finally
                {
                    LockManager.TryUnlock(@lock);
                }
            }
            else
            {
                Console.WriteLine($"{this.GetType().Name} cache hit for key:{key}");
            }

            if (cacheUpdated)
            {
                _ = Task.Run(() => this.OnCacheUpdated?.Invoke(this, new CacheUpdatedEventArgs<T>(key, result)));
            }

            return result;
        }

        public T? GetOrDefault(string key)
        {
            T? result = this.Cache.Get(key) as T;
            return result;
        }

        private async Task<T?> TryGetValueFromValueFactory(
            string key,
            Func<string, Task<T?>>? valueFactory = null)
        {
            if (valueFactory == null)
            {
                valueFactory = this.DefaultValueFactory;
            }

            T? result = null;
            try
            {
                result = await valueFactory(key);
            }
            catch (Exception e)
            {
                Console.WriteLine($"ValueFactory failed for Key:{key}, exception {e}");
            }

            return result;
        }

        private CacheItemPolicy GetCacheItemPolicy()
        {
            var policy = new CacheItemPolicy();
            if (this.ExpireAfter != null)
            {
                policy.AbsoluteExpiration = DateTimeOffset.UtcNow.Add(this.ExpireAfter.Value);
            }

            return policy;
        }

        private string GetCacheKeyLockName(string key)
        {
            return $"{this.CacheId}/{this.Cache.Name}/{key}";
        }

        public void Dispose()
        {
            Cache.Dispose();
        }
    }

    public class CacheUpdatedEventArgs<T> : EventArgs
    {
        public CacheUpdatedEventArgs(string key, T? value)
        {
            this.Key = key;
            this.Value = value;
        }

        public string Key { get; set; }

        public T? Value { get; set; }
    }
}
