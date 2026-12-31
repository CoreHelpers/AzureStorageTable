using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Azure;
using Azure.Data.Tables;
using CoreHelpers.WindowsAzure.Storage.Table.Serialization;
using CoreHelpers.WindowsAzure.Storage.Table.Internal;

namespace CoreHelpers.WindowsAzure.Storage.Table
{
    public partial class StorageContext : IStorageContext
    {
        public async Task<T> GetAsync<T>(string partitionKey, string rowKey) where T : class, new()
        {
            if (partitionKey == null)
                throw new ArgumentNullException(nameof(partitionKey));
            if (rowKey == null)
                throw new ArgumentNullException(nameof(rowKey));
            if (partitionKey.Length == 0)
                throw new ArgumentException("Partition key cannot be empty.", nameof(partitionKey));
            if (rowKey.Length == 0)
                throw new ArgumentException("Row key cannot be empty.", nameof(rowKey));

            var client = GetTableClient<T>();
            var observer = GetDelegate();
            observer?.OnQuerying(typeof(T), null, 1, false);
            Exception failure = null;
            try
            {
                var response = await client.GetEntityAsync<TableEntity>(partitionKey, rowKey);
                return TableEntityDynamic.fromEntity<T>(response.Value, GetEntityMapper<T>());
            }
            catch (RequestFailedException e) when (e.Status == 404 &&
                (e.ErrorCode == "ResourceNotFound" || e.ErrorCode == "EntityNotFound" ||
                 (e.ErrorCode == "TableNotFound" && IsAutoCreateTableEnabled())))
            {
                return null;
            }
            catch (Exception e)
            {
                failure = e;
                throw;
            }
            finally
            {
                observer?.OnQueryed(typeof(T), null, 1, false, failure);
            }
        }

        public async Task<T> QueryAsync<T>(string partitionKey, string rowKey, int maxItems = 0) where T : class, new()
             => (await Query<T>().InPartition(partitionKey).GetItem(rowKey).LimitTo(maxItems).Now()).FirstOrDefault<T>();

        public async Task<IEnumerable<T>> QueryAsync<T>(string partitionKey, IEnumerable<QueryFilter> queryFilters, int maxItems = 0) where T : class, new()
            => await Query<T>().InPartition(partitionKey).Filter(queryFilters).LimitTo(maxItems).Now();

        public async Task<IEnumerable<T>> QueryAsync<T>(string partitionKey, int maxItems = 0) where T : class, new()
            => await Query<T>().InPartition(partitionKey).LimitTo(maxItems).Now();

        public async Task<IEnumerable<T>> QueryAsync<T>(int maxItems = 0) where T : class, new()
            => await Query<T>().InPartition(null).LimitTo(maxItems).Now();

        public IStorageContextQueryWithPartitionKey<T> Query<T>() where T : class, new()
        {
            return new StorageContextQueryWithPartitionKey<T>(this);
        }
    }
}