using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace BeyondTheWalls;

/// <summary>Snapshot the last on-disk morning, before upgrading any mod record.</summary>
public static class FarmBackup
{
    public static string Create(string? savePath)
    {
        if (string.IsNullOrWhiteSpace(savePath)) throw new IOException("No save folder is available.");
        var farm = new DirectoryInfo(savePath);
        if (farm.Parent?.Parent == null || !farm.Exists || farm.Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("Cannot locate a regular farm directory.");
        // Reject links rather than following arbitrary targets into the backup.
        var files = new SortedDictionary<string,string>(StringComparer.Ordinal);
        void Collect(DirectoryInfo folder)
        {
            foreach (var entry in folder.EnumerateFileSystemInfos())
            {
                if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
                    throw new IOException("Save directory contains a link.");
                if (entry is DirectoryInfo child) Collect(child);
                else files.Add(Path.GetRelativePath(farm.FullName,entry.FullName).Replace('\\','/'),entry.FullName);
            }
        }
        Collect(farm);
        if (!files.ContainsKey(farm.Name) || !files.ContainsKey("SaveGameInfo"))
            throw new IOException("Incomplete save folder.");

        using var sha = SHA256.Create();
        byte[] Digest(string path)
        {
            using var stream = File.OpenRead(path);
            return sha.ComputeHash(stream);
        }
        var hashes = files.ToDictionary(f => f.Key,f => Digest(f.Value));
        string manifest = string.Join("\n",files.Keys.Select(k => Convert.ToHexString(hashes[k])+" "+k));
        string id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(manifest)));
        string root = Path.Combine(farm.Parent.Parent.FullName,"BeyondTheWalls-Backups",farm.Name);
        Directory.CreateDirectory(root);
        string path = Path.Combine(root,$"pre-v2-{id}.zip");

        void Verify(string archive)
        {
            using var zip = ZipFile.OpenRead(archive);
            if (zip.Entries.Count != files.Count) throw new InvalidDataException("Backup file count mismatch.");
            foreach (var pair in hashes)
            {
                var entry = zip.GetEntry(farm.Name+"/"+pair.Key) ?? throw new InvalidDataException("Missing backup entry.");
                using var stream = entry.Open();
                if (!sha.ComputeHash(stream).SequenceEqual(pair.Value))
                    throw new InvalidDataException("Backup verification failed.");
            }
        }

        if (File.Exists(path)) { Verify(path); return path; }
        string temp = Path.Combine(root,Guid.NewGuid()+".tmp");
        try
        {
            using (var zip = ZipFile.Open(temp,ZipArchiveMode.Create))
                foreach (var file in files)
                    zip.CreateEntryFromFile(file.Value,farm.Name+"/"+file.Key,CompressionLevel.Fastest);
            Verify(temp);
            File.Move(temp,path);
            return path;
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
