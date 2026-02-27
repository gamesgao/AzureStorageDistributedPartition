using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

namespace DistributedLock
{
    public class OwnerRecord : Dictionary<string, string>
    {
        public OwnerRecord()
        {
        }

        public OwnerRecord(IDictionary<string, string> dictionary) : base(dictionary)
        {
        }

        public DateTimeOffset ExpireTime
        {
            get
            {
                return this.TryGetValue(nameof(ExpireTime), out string? valueString) ?
                    DateTimeOffset.TryParse(valueString, out DateTimeOffset value) ? value : DateTimeOffset.MinValue :
                    DateTimeOffset.MinValue;
            }

            set
            {
                this[nameof(ExpireTime)] = value.ToString("O");
            }
        }

        // This should use download time instead?
        public bool Expired => this.ExpireTime < DateTimeOffset.UtcNow;
    }

    public class LockRecord : Dictionary<string, string>
    {
        public LockRecord() : base()
        {
        }

        public LockRecord(IDictionary<string, string> dictionary) : base(dictionary)
        {
        }

        public string? OwnerId
        {
            get
            {
                return this.TryGetValue(nameof(OwnerId), out string? value) ? value : default;
            }

            set
            {
                this[nameof(OwnerId)] = value ?? string.Empty;
            }
        }
    }

    public class DistributedLockManager
    {
        private const string LockContainerName = "lock";

        public BlobContainerClient LockContainerClient { get; set; }

        public OwnerManager OwnerManager { get; set; }

        public DistributedLockManager(
            StorageAccountAccess storageAccountAccess,
            OwnerManager ownerManager)
        {
            this.OwnerManager = ownerManager;

            // Create a BlobServiceClient that will authenticate through key
            this.LockContainerClient = storageAccountAccess.BlobClient.GetBlobContainerClient(LockContainerName);

            // Create the container if it does not exist
            this.LockContainerClient.CreateIfNotExists();
        }

        public async Task<bool> AcquireLockAsync(string lockName)
        {
            var lockClient = this.LockContainerClient.GetBlobClient(lockName);
            var lockMetadata = new LockRecord();
            lockMetadata.OwnerId = Program.PartitionId.ToString();

            try
            {
                BlobUploadOptions blobUploadOptions = new BlobUploadOptions
                {
                    Metadata = lockMetadata,
                    Conditions = new BlobRequestConditions()
                    {
                        IfNoneMatch = ETag.All
                    }
                };

                await lockClient.UploadAsync(Stream.Null, blobUploadOptions);
            }
            catch (RequestFailedException lockException) when (lockException.ErrorCode == BlobErrorCode.BlobAlreadyExists)
            {
                // Lock confilct
                var lockProperties = await lockClient.GetPropertiesAsync();
                var lockRecord = new LockRecord(lockProperties.Value.Metadata);
                var lockOwnerId = lockRecord.OwnerId ?? string.Empty;
                var etag = lockProperties.Value.ETag;

                if (!string.Equals(lockOwnerId, Program.PartitionId.ToString()))
                {
                    bool ownerExpired = await this.OwnerManager.IsOwnerExpired(lockOwnerId);
                    if (!ownerExpired)
                    {
                        return false;
                    }
                    else
                    {
                        BlobUploadOptions blobUploadOptions = new BlobUploadOptions
                        {
                            Metadata = lockMetadata,
                            Conditions = new BlobRequestConditions()
                            {
                                IfMatch = etag
                            }
                        };

                        try
                        {
                            await lockClient.UploadAsync(Stream.Null, blobUploadOptions);
                        }
                        catch
                        {
                            return false;
                        }
                    }
                }
                else
                {
                    // Reentrant Lock
                    return false;
                }
            }
            catch
            {
                return false;
            }

            return true;
        }

        public async Task<bool> ReleaseLockAsync(string lockName)
        {
            var lockClient = this.LockContainerClient.GetBlobClient(lockName);

            try
            {
                var lockProperties = await lockClient.GetPropertiesAsync();
                var lockRecord = new LockRecord(lockProperties.Value.Metadata);
                var lockOwnerId = lockRecord.OwnerId ?? string.Empty;
                var etag = lockProperties.Value.ETag;

                if (!string.Equals(lockOwnerId, Program.PartitionId.ToString()))
                {
                    return false;
                }

                var result = await lockClient.DeleteIfExistsAsync(conditions: new BlobRequestConditions()
                {
                    IfMatch = etag
                });

                return result.Value;
            }
            catch (Azure.RequestFailedException ex) when (ex.Status == 404)
            {
                // Blob不存在，锁已经被释放或者从未获取过
                return false;
            }
        }
    }
}
