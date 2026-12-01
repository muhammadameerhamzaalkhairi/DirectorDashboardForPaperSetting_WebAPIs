namespace WebAPIs.Services.Common;

// * Saves and locates files under the FileStorage folder
// ? Files are never served directly; endpoints check access and then stream them.
// ? FileStorage:RootPath is relative to the API folder unless it is an absolute path.
public class FileStorageService
{
    private readonly string _rootPath;

    public FileStorageService(IConfiguration configuration, IWebHostEnvironment environment)
    {
        string configured = configuration.GetValue<string>("FileStorage:RootPath") ?? "FileStorage";
        _rootPath = Path.GetFullPath(Path.IsPathRooted(configured) ? configured : Path.Combine(environment.ContentRootPath, configured));
    }

    // * Save bytes under a random name and return the storage key (folder/name)
    public async Task<string> SaveAsync(string folder, string extension, byte[] content)
    {
        string fileName = Guid.NewGuid().ToString("N") + extension;
        string storageKey = folder + "/" + fileName;
        string fullPath = GetFullPath(storageKey);

        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        await File.WriteAllBytesAsync(fullPath, content);
        return storageKey;
    }

    // * Save bytes at a path chosen by the caller (relative to the storage root)
    public async Task SaveAtAsync(string relativePath, byte[] content)
    {
        string fullPath = GetFullPath(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        await File.WriteAllBytesAsync(fullPath, content);
    }

    // ! Resolve a storage key and refuse anything that points outside the storage root
    public string GetFullPath(string storageKey)
    {
        string fullPath = Path.GetFullPath(Path.Combine(_rootPath, storageKey));
        string rootWithSeparator = _rootPath.EndsWith(Path.DirectorySeparatorChar) ? _rootPath : _rootPath + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Storage key points outside file storage.");
        }

        return fullPath;
    }

    public void Delete(string storageKey)
    {
        string fullPath = GetFullPath(storageKey);
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }
    }
}
