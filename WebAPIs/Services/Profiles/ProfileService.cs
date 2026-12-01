using System.Data;
using System.Security.Cryptography;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using WebAPIs.Data;
using WebAPIs.Errors;
using WebAPIs.Models.Profiles;
using WebAPIs.Services.Common;
using WebAPIs.Services.Staff;

namespace WebAPIs.Services.Profiles;

// * A stored profile photo ready to stream
public class ProfilePhotoFile
{
    public string FullPath { get; set; } = "";
    public string MimeType { get; set; } = "";
}

// * Each user's own profile: name, phone and profile photo
// ? Bytes live in FileStorage/ProfileImages; FILE_ASSET and APP_USER.profile_photo_file_asset_id hold the metadata.
// ! Email and designation are changed by Data Cell, roles by the Director; never here.
public class ProfileService
{
    public const long MaxPhotoBytes = 2 * 1024 * 1024;
    private const string PhotoFolder = "ProfileImages";

    private readonly BiitDbContext _db;
    private readonly FileStorageService _fileStorage;
    private readonly StaffDirectoryService _staffDirectory;
    private readonly ILogger<ProfileService> _logger;

    public ProfileService(BiitDbContext db, FileStorageService fileStorage, StaffDirectoryService staffDirectory, ILogger<ProfileService> logger)
    {
        _db = db;
        _fileStorage = fileStorage;
        _staffDirectory = staffDirectory;
        _logger = logger;
    }

    public async Task<ProfileResponse> GetAsync(int userId)
    {
        // ! Same columns as dbo.usp_GetProfile: never the password hash
        var user = await _db.AppUsers.AsNoTracking()
            .Where(u => u.UserId == userId && u.IsActive)
            .Select(u => new
            {
                u.UserId,
                u.StaffNumber,
                u.FullName,
                u.Email,
                u.PhoneNumber,
                u.Designation,
                DepartmentCode = u.HomeDepartment == null ? null : u.HomeDepartment.DepartmentCode,
                u.ProfilePhotoFileAssetId
            })
            .FirstOrDefaultAsync();
        if (user == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Active account not found.");
        }

        ProfileResponse profile = new ProfileResponse();
        profile.UserId = user.UserId;
        profile.StaffNumber = user.StaffNumber;
        profile.FullName = user.FullName;
        profile.Email = user.Email;
        profile.PhoneNumber = user.PhoneNumber;
        profile.Designation = user.Designation;
        profile.HomeDepartmentCode = user.DepartmentCode;
        profile.HasPhoto = user.ProfilePhotoFileAssetId != null;
        profile.PhotoUrl = profile.HasPhoto ? $"/api/staff/{user.UserId}/photo" : null;
        profile.ActiveRoles = await _staffDirectory.GetActiveRolesAsync(userId);
        return profile;
    }

    // * Update name and phone; the current photo is kept
    public async Task<ProfileResponse> UpdateAsync(int userId, UpdateProfileRequest request)
    {
        int? currentPhotoId = await GetCurrentPhotoIdAsync(userId);
        await CallUpdateProfileAsync(userId, request.FullName.Trim(), request.PhoneNumber, currentPhotoId);
        _logger.LogInformation("User {UserId} updated their profile", userId);
        return await GetAsync(userId);
    }

    // * Save a new photo, register it, then point the profile at it
    public async Task<ProfileResponse> UploadPhotoAsync(int userId, IFormFile? file)
    {
        if (file == null || file.Length == 0)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "Choose an image to upload.");
        }

        if (file.Length > MaxPhotoBytes)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "The profile photo must be 2 MB or smaller.");
        }

        using MemoryStream buffer = new MemoryStream();
        await file.CopyToAsync(buffer);
        byte[] bytes = buffer.ToArray();

        // ! Trust the file's bytes, not its name or the content type the browser sent
        (string MimeType, string Extension)? imageType = ImageTypeDetector.Detect(bytes);
        if (imageType == null)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "Upload a PNG, JPEG or WebP image.");
        }

        var user = await _db.AppUsers.AsNoTracking()
            .Where(u => u.UserId == userId && u.IsActive)
            .Select(u => new { u.FullName, u.PhoneNumber })
            .FirstOrDefaultAsync();
        if (user == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Active account not found.");
        }

        string storageKey = await _fileStorage.SaveAsync(PhotoFolder, imageType.Value.Extension, bytes);
        try
        {
            string originalName = Path.GetFileName(file.FileName);
            int fileAssetId = await StoredProcedure.ExecuteForIdAsync(_db, "dbo.usp_RegisterFile",
                new SqlParameter("@ActorId", SqlDbType.Int) { Value = userId },
                new SqlParameter("@StorageKey", SqlDbType.NVarChar, 256) { Value = storageKey },
                new SqlParameter("@OriginalName", SqlDbType.NVarChar, 256) { Value = originalName.Length > 256 ? originalName.Substring(0, 256) : originalName },
                new SqlParameter("@MimeType", SqlDbType.NVarChar, 128) { Value = imageType.Value.MimeType },
                new SqlParameter("@Checksum", SqlDbType.NVarChar, 256) { Value = "sha256:" + Convert.ToHexString(SHA256.HashData(bytes)) });

            await CallUpdateProfileAsync(userId, user.FullName, user.PhoneNumber, fileAssetId);
            _logger.LogInformation("User {UserId} uploaded profile photo file {FileAssetId}", userId, fileAssetId);
        }
        catch
        {
            // ? Do not leave an orphaned image when registration or the profile update fails
            _fileStorage.Delete(storageKey);
            throw;
        }

        return await GetAsync(userId);
    }

    // * Remove the photo from the profile (the file record is kept as history)
    public async Task<ProfileResponse> RemovePhotoAsync(int userId)
    {
        var user = await _db.AppUsers.AsNoTracking()
            .Where(u => u.UserId == userId && u.IsActive)
            .Select(u => new { u.FullName, u.PhoneNumber })
            .FirstOrDefaultAsync();
        if (user == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Active account not found.");
        }

        await CallUpdateProfileAsync(userId, user.FullName, user.PhoneNumber, null);
        _logger.LogInformation("User {UserId} removed their profile photo", userId);
        return await GetAsync(userId);
    }

    // * Find a staff member's current photo for streaming
    public async Task<ProfilePhotoFile> GetPhotoAsync(int userId)
    {
        var photo = await _db.AppUsers.AsNoTracking()
            .Where(u => u.UserId == userId && u.ProfilePhotoFileAssetId != null)
            .Select(u => new { u.ProfilePhotoFileAsset!.StorageKey, u.ProfilePhotoFileAsset.MimeType })
            .FirstOrDefaultAsync();
        if (photo == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "This staff member has no profile photo.");
        }

        string fullPath = _fileStorage.GetFullPath(photo.StorageKey);
        if (!File.Exists(fullPath))
        {
            _logger.LogWarning("Profile photo file for user {UserId} is missing from storage", userId);
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "The profile photo file is missing.");
        }

        return new ProfilePhotoFile { FullPath = fullPath, MimeType = photo.MimeType };
    }

    private async Task<int?> GetCurrentPhotoIdAsync(int userId)
    {
        return await _db.AppUsers.AsNoTracking()
            .Where(u => u.UserId == userId)
            .Select(u => u.ProfilePhotoFileAssetId)
            .FirstOrDefaultAsync();
    }

    // ? dbo.usp_UpdateProfile sets name, phone and photo together, so every call passes all three
    private async Task CallUpdateProfileAsync(int userId, string fullName, string? phone, int? photoFileId)
    {
        string phoneText = (phone ?? "").Trim();
        await StoredProcedure.ExecuteAsync(_db, "dbo.usp_UpdateProfile",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = userId },
            new SqlParameter("@FullName", SqlDbType.NVarChar, 200) { Value = fullName },
            new SqlParameter("@Phone", SqlDbType.NVarChar, 30) { Value = phoneText.Length == 0 ? DBNull.Value : phoneText },
            new SqlParameter("@PhotoFileId", SqlDbType.Int) { Value = (object?)photoFileId ?? DBNull.Value });
    }
}
