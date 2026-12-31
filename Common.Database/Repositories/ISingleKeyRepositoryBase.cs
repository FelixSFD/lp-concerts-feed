namespace Common.Database.Repositories;

public interface ISingleKeyRepositoryBase<TDataObject, TPrimaryKey>
{
    /// <summary>
    /// Returns the <typeparamref name="TDataObject" /> by its primary key of type <typeparamref name="TPrimaryKey"/>
    /// and loads foreign key references
    /// </summary>
    /// <param name="primaryKey">Primary Key</param>
    /// <param name="cancellationToken"></param>
    /// <returns>Found entry or null if it was not found</returns>
    public Task<TDataObject?> GetByPrimaryKeyAsync(TPrimaryKey primaryKey, CancellationToken cancellationToken = default);
    
    /// <summary>
    /// Returns every <typeparamref name="TDataObject" /> by its primary key of type <typeparamref name="TPrimaryKey"/>
    /// </summary>
    /// <param name="primaryKeys">Primary Keys of the objects to retrieve</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public IAsyncEnumerable<TDataObject?> GetByPrimaryKeysAsync(IAsyncEnumerable<TPrimaryKey> primaryKeys, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the <typeparamref name="TDataObject" /> by its primary key of type <typeparamref name="TPrimaryKey"/>.
    /// To load the references, use <see cref="GetByPrimaryKeyAsync"/> instead.
    /// </summary>
    /// <param name="primaryKey">Primary Key</param>
    /// <param name="cancellationToken"></param>
    /// <returns>Found entry or null if it was not found</returns>
    public Task<TDataObject?> GetByPrimaryKeyWithoutReferencesAsync(TPrimaryKey primaryKey, CancellationToken cancellationToken = default);
}