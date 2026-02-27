using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DistributedLock
{
    public static class Extension
    {
        public static Response<BlobContentInfo> Upload<T>(this BlobClient blobClient, T obj, BlobUploadOptions blobUploadOptions)
        {
            string objString = JsonConvert.SerializeObject(obj);
            var content = Encoding.UTF8.GetBytes(objString);
            if (blobUploadOptions == null)
            {
                // Do not allow unconditional overwrite
                blobUploadOptions = new BlobUploadOptions()
                {
                    Conditions = new BlobRequestConditions()
                    {
                        IfNoneMatch = ETag.All
                    }
                };
            }

            using (var ms = new MemoryStream(content))
            {
                return blobClient.Upload(ms, blobUploadOptions);
            }
        }

        public static (T?, ETag) Download<T>(this BlobClient blobClient)
        {
            var content = blobClient.DownloadContent();
            string resultString = content.Value.Content.ToString();
            T? result = default(T);
            if (!string.IsNullOrEmpty(resultString))
            {
                result = JsonConvert.DeserializeObject<T>(resultString);
            }

            return (result, content.Value.Details.ETag);
        }
    }
}
