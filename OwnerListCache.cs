using Azure.Storage.Blobs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DistributedLock
{
    public class OwnerListCache : SynchronizedCache<List<string>>
    {
        public const string Key = nameof(OwnerListCache);

        public BlobContainerClient OwnerContainerClient { get; set; }

        public OwnerCache OwnerCache { get; set; }

        public OwnerListCache(
            OwnerCache ownerCache,
            BlobContainerClient ownerContainerClient) : base(nameof(OwnerListCache))
        {
            this.OwnerCache = ownerCache;
            this.OwnerContainerClient = ownerContainerClient;
        }

        public override Func<string, Task<List<string>?>> DefaultValueFactory => async (key) => await this.GetOwnerList();

        private async Task<List<string>> GetOwnerList()
        {
            var ownerRecordBlobList = new List<Azure.Storage.Blobs.Models.BlobItem>();
            await foreach (var blob in this.OwnerContainerClient.GetBlobsAsync())
            {
                ownerRecordBlobList.Add(blob);
            }
            foreach (var ownerRecordBlob in ownerRecordBlobList)
            {
                await this.OwnerCache.UpdateAsync(
                    ownerRecordBlob.Name,
                    (key) => Task.FromResult<OwnerRecord?>(new OwnerRecord(ownerRecordBlob.Metadata)));
            }

            return ownerRecordBlobList.Select(ownerRecordBlob => ownerRecordBlob.Name).ToList();
        }

        public async Task<List<string>?> UpdateAsync(
            Func<string, Task<List<string>?>>? valueFactory = null)
        {
            return await this.UpdateAsync(
                OwnerListCache.Key,
                valueFactory);
        }

        public async Task<List<string>?> GetOrUpdateAsync(
            Func<string, Task<List<string>?>>? valueFactory = null)
        {
            return await this.GetOrUpdateAsync(
                OwnerListCache.Key,
                valueFactory);
        }

        public async Task<List<string>> GetAvailableOwnerList()
        {
            var ownerList = await this.GetOrUpdateAsync();
            var availableOwnerList = new List<string>();
            if (ownerList != null)
            {
                foreach (var ownerId in ownerList)
            {
                if (!await this.OwnerCache.IsOwnerExpired(ownerId))
                {
                    availableOwnerList.Add(ownerId);
                }
            }
            }

            return availableOwnerList;
        }
    }
}
