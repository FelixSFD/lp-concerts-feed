using System.Linq.Expressions;
using Common.Database.DataObjects;
using Common.Database.Repositories;
using Common.Telemetry;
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

    public async IAsyncEnumerable<TDataObject?> GetByPrimaryKeysAsync(IAsyncEnumerable<TPrimaryKey> primaryKeys, CancellationToken cancellationToken = default)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.SetTag("repository", GetType().Name);
        
        var ids = await primaryKeys.ToListAsync(cancellationToken);
        activity?.SetTag("primaryKeyCount", ids.Count);

        var entityType = DbSet.EntityType;

        var primaryKey = entityType.FindPrimaryKey()
                         ?? throw new InvalidOperationException(
                             $"Entity type {typeof(TDataObject).Name} has no primary key.");

        if (primaryKey.Properties.Count != 1)
            throw new NotSupportedException("Composite primary keys are not supported.");

        var keyProperty = primaryKey.Properties[0];

        var parameter = Expression.Parameter(typeof(TDataObject), "entity");

        var propertyAccess = Expression.Call(
            typeof(EF),
            nameof(EF.Property),
            [keyProperty.ClrType],
            parameter,
            Expression.Constant(keyProperty.Name));

        var containsMethod = typeof(Enumerable)
            .GetMethods()
            .Single(m => m.Name == nameof(Enumerable.Contains)
                         && m.GetParameters().Length == 2)
            .MakeGenericMethod(keyProperty.ClrType);

        var containsExpression = Expression.Call(
            containsMethod,
            Expression.Constant(ids),
            propertyAccess);

        var predicate = Expression.Lambda<Func<TDataObject, bool>>(
            containsExpression,
            parameter);

        await foreach(var entity in DbSet.Where(predicate).AsAsyncEnumerable().WithCancellation(cancellationToken))
            yield return entity;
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