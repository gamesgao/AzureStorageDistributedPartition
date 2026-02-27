using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DistributedLock
{
    public class OwnerCache : SynchronizedCache<OwnerRecord>
    {
        public BlobContainerClient OwnerContainerClient { get; set; }

        public OwnerCache(BlobContainerClient ownerContainerClient) : base(nameof(OwnerCache))
        {
            this.OwnerContainerClient = ownerContainerClient;
        }

        public override Func<string, Task<OwnerRecord?>> DefaultValueFactory => this.GetOwnerRecord;

        private async Task<OwnerRecord?> GetOwnerRecord(string ownerId)
        {
            var ownerClient = this.OwnerContainerClient.GetBlobClient(ownerId);
            OwnerRecord? ownerRecord = null;
            try
            {
                var ownerProperties = await ownerClient.GetPropertiesAsync();
                ownerRecord = new OwnerRecord(ownerProperties.Value.Metadata);
            }
            catch (RequestFailedException ownerException) when (ownerException.ErrorCode == BlobErrorCode.BlobNotFound)
            {
            }

            return ownerRecord;
        }

        public async Task<bool> IsOwnerExpired(string ownerId)
        {
            var ownerRecord = await this.GetOrUpdateAsync(ownerId);
            if (ownerRecord == null ||
                ownerRecord.Expired)
            {
                ownerRecord = await this.UpdateAsync(ownerId);
            }

            return ownerRecord?.Expired ?? true;
        }
    }
}
