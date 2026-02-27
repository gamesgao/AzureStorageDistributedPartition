using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Caching;
using System.Text;
using System.Threading.Tasks;

namespace DistributedLock
{
    public class OwnerManager
    {
        private const string OwnerContainerName = "owner";
        private const int OwnerRefreshTimeInSeconds = 5;

        public BlobContainerClient OwnerContainerClient { get; set; }

        public BlobClient OwnerClient { get; set; }

        public OwnerCache OwnerCache { get; set; }

        public OwnerListCache OwnerListCache { get; set; }

        public OwnerManager(StorageAccountAccess storageAccountAccess) 
        {
            this.OwnerContainerClient = storageAccountAccess.BlobClient.GetBlobContainerClient(OwnerContainerName);
            this.OwnerContainerClient.CreateIfNotExists();
            this.OwnerClient = this.OwnerContainerClient.GetBlobClient(Program.PartitionId.ToString());
            this.OwnerCache = new OwnerCache(this.OwnerContainerClient);
            this.OwnerListCache = new OwnerListCache(this.OwnerCache, this.OwnerContainerClient);
            this.OwnerListCache.ExpireAfter = TimeSpan.FromSeconds(OwnerRefreshTimeInSeconds);

            // TODO: Add IDispose or CancellationToken
            Task.Factory.StartNew(() => this.OwnerRefresh(), TaskCreationOptions.LongRunning);
        }

        private async Task OwnerRefresh()
        {
            while (true)
            {
                try
                {
                    var ownerMetadata = new OwnerRecord();
                    ownerMetadata.ExpireTime = DateTimeOffset.UtcNow.AddSeconds(OwnerRefreshTimeInSeconds * 3);
                    BlobUploadOptions blobUploadOptions = new BlobUploadOptions
                    {
                        Metadata = ownerMetadata,
                    };

                    await this.OwnerClient.UploadAsync(Stream.Null, blobUploadOptions);
                    await Task.Delay(OwnerRefreshTimeInSeconds * 1000);
                }
                catch (Exception)
                {
                    throw;
                }
            }
        }

        public async Task<bool> IsOwnerExpired(string ownerId)
        {
            if (ownerId == Program.PartitionId.ToString())
            {
                return false;
            }

            bool ownerExpired = await this.OwnerCache.IsOwnerExpired(ownerId);
            return ownerExpired;
        }

        public async Task<List<string>> GetAvailableOwnerList()
        {
            return await this.OwnerListCache.GetAvailableOwnerList();
        }
    }
}
