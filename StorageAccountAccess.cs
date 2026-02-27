using Azure.Storage.Blobs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DistributedLock
{
    public class StorageAccountAccess
    {
        public BlobServiceClient BlobClient { get; set; }

        public StorageAccountAccess(string connectionString) 
        {
            // Create a BlobServiceClient that will authenticate through key
            this.BlobClient = new BlobServiceClient(connectionString);
        }
    }
}
