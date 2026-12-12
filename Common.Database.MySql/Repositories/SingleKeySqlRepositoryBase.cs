using Common.Database.DataObjects;
using Common.Database.Repositories;
using Common.Utils.Diagnostics;
using Microsoft.EntityFrameworkCore;

namespace Common.Database.MySql.Repositories;

public abstract class SingleKeySqlRepositoryBase<TDataObject, TPrimaryKey> : SqlRepositoryBase<TDataObject>, ISingleKeyRepositoryBase<TDataObject, TPrimaryKey>
    where TDataObject : BaseDo
{
    public SingleKeySqlRepositoryBase(DbContext dbContext, DbSet<TDataObject> dbSet) : base(dbContext, dbSet)
    {
    }

    /// <inheritdoc />
    public virtual async Task<TDataObject?> GetByPrimaryKeyAsync(TPrimaryKey primaryKey, CancellationToken cancellationToken = default)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.SetTag("repository", GetType().Name);
        activity?.SetTag("primaryKeyType", primaryKey?.GetType().Name);
        activity?.SetTag("primaryKey", primaryKey);
        
        var loadedObject = await GetByPrimaryKeyWithoutReferencesAsync(primaryKey, cancellationToken);
        if (loadedObject == null)
            return null;
        
        using var loadReferencesActivity = ActivitySourceProvider.Default.StartActivity(nameof(LoadReferences));
        return await LoadReferences(loadedObject);
    }

    /// <inheritdoc/>
    public virtual async Task<TDataObject?> GetByPrimaryKeyWithoutReferencesAsync(TPrimaryKey primaryKey, CancellationToken cancellationToken = default)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.SetTag("repository", GetType().Name);
        activity?.SetTag("primaryKeyType", primaryKey?.GetType().Name);
        activity?.SetTag("primaryKey", primaryKey);
        
       return await DbSet.FindAsync([primaryKey], cancellationToken);
    }
}