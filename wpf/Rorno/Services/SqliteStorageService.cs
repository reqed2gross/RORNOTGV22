using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.IO;
using Rorno.Models;

namespace Rorno.Services
{
    public class SqliteStorageService : IDisposable
    {
        private readonly string _connectionString;
        private readonly object _syncLock = new object();

        public string DatabasePath { get; private set; }

        public SqliteStorageService(string databasePath)
        {
            DatabasePath = databasePath;
            string dir = Path.GetDirectoryName(databasePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            _connectionString = "Data Source=" + databasePath + ";Version=3;Journal Mode=WAL;";
        }

        private const int CurrentSchemaVersion = 1;

        public void Initialize()
        {
            lock (_syncLock)
            {
                using (SQLiteConnection conn = new SQLiteConnection(_connectionString))
                {
                    conn.Open();
                    EnsureBaselineTables(conn);

                    int version = GetUserVersion(conn);
                    if (version < 1)
                    {
                        using (SQLiteTransaction tx = conn.BeginTransaction())
                        {
                            using (SQLiteCommand cmd = conn.CreateCommand())
                            {
                                cmd.Transaction = tx;
                                cmd.CommandText = @"
CREATE TABLE IF NOT EXISTS PinnedPosts (
    Id INTEGER PRIMARY KEY,
    Owner TEXT NOT NULL,
    Tags TEXT NOT NULL,
    PreviewUrl TEXT NOT NULL,
    FileUrl TEXT NOT NULL,
    LocalPath TEXT NOT NULL,
    Rating TEXT NOT NULL,
    Width INTEGER NOT NULL,
    Height INTEGER NOT NULL,
    Score INTEGER NOT NULL,
    IsVideo INTEGER NOT NULL,
    CreatedAtText TEXT NOT NULL,
    FileSizeBytes INTEGER NOT NULL,
    IsPinned INTEGER NOT NULL DEFAULT 1,
    PinnedUtc TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS IX_PinnedPosts_PinnedUtc ON PinnedPosts (PinnedUtc DESC);";
                                cmd.ExecuteNonQuery();
                            }
                            SetUserVersion(conn, tx, CurrentSchemaVersion);
                            tx.Commit();
                        }
                    }
                }
            }
        }

        private static void EnsureBaselineTables(SQLiteConnection conn)
        {
            using (SQLiteCommand cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
CREATE TABLE IF NOT EXISTS LikedPosts (
    Id INTEGER PRIMARY KEY,
    Owner TEXT NOT NULL,
    Tags TEXT NOT NULL,
    PreviewUrl TEXT NOT NULL,
    FileUrl TEXT NOT NULL,
    Rating TEXT NOT NULL,
    Width INTEGER NOT NULL,
    Height INTEGER NOT NULL,
    Score INTEGER NOT NULL,
    IsVideo INTEGER NOT NULL,
    CreatedAtText TEXT NOT NULL,
    FileSizeBytes INTEGER NOT NULL,
    LikedUtc TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS HistoryIds (
    Id INTEGER PRIMARY KEY,
    SeenUtc TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS DownloadedPosts (
    Id INTEGER PRIMARY KEY,
    Owner TEXT NOT NULL,
    Tags TEXT NOT NULL,
    PreviewUrl TEXT NOT NULL,
    FileUrl TEXT NOT NULL,
    LocalPath TEXT NOT NULL,
    Rating TEXT NOT NULL,
    Width INTEGER NOT NULL,
    Height INTEGER NOT NULL,
    Score INTEGER NOT NULL,
    IsVideo INTEGER NOT NULL,
    CreatedAtText TEXT NOT NULL,
    FileSizeBytes INTEGER NOT NULL,
    DownloadedUtc TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS ViewedIds (
    Id INTEGER PRIMARY KEY,
    ViewedUtc TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS PostRatings (
    Id INTEGER PRIMARY KEY,
    Stars INTEGER NOT NULL,
    UpdatedUtc TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS VideoPositions (
    Id INTEGER PRIMARY KEY,
    PositionSeconds REAL NOT NULL,
    UpdatedUtc TEXT NOT NULL
);";
                cmd.ExecuteNonQuery();
            }
        }

        private static int GetUserVersion(SQLiteConnection conn)
        {
            using (SQLiteCommand cmd = new SQLiteCommand("PRAGMA user_version;", conn))
            {
                object raw = cmd.ExecuteScalar();
                if (raw == null || raw == DBNull.Value)
                {
                    return 0;
                }
                return Convert.ToInt32(raw);
            }
        }

        private static void SetUserVersion(SQLiteConnection conn, SQLiteTransaction tx, int version)
        {
            using (SQLiteCommand cmd = new SQLiteCommand("PRAGMA user_version = " + version + ";", conn, tx))
            {
                cmd.ExecuteNonQuery();
            }
        }

        public List<PostItem> GetLikedPosts()
        {
            List<PostItem> result = new List<PostItem>();
            lock (_syncLock)
            {
                using (SQLiteConnection conn = new SQLiteConnection(_connectionString))
                {
                    conn.Open();
                    using (SQLiteCommand cmd = new SQLiteCommand(
                        "SELECT Id, Owner, Tags, PreviewUrl, FileUrl, Rating, Width, Height, Score, IsVideo, CreatedAtText, FileSizeBytes FROM LikedPosts ORDER BY LikedUtc DESC;",
                        conn))
                    using (SQLiteDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            PostItem item = new PostItem
                            {
                                Id = reader.GetInt64(0),
                                Owner = reader.GetString(1),
                                Tags = reader.GetString(2),
                                PreviewUrl = reader.GetString(3),
                                FileUrl = reader.GetString(4),
                                Rating = reader.GetString(5),
                                Width = reader.GetInt32(6),
                                Height = reader.GetInt32(7),
                                Score = reader.GetInt32(8),
                                IsVideo = reader.GetInt32(9) == 1,
                                CreatedAtText = reader.GetString(10),
                                FileSizeBytes = reader.GetInt64(11),
                                IsLiked = true,
                                StatusText = "В избранном"
                            };
                            result.Add(item);
                        }
                    }
                }
            }
            return result;
        }

        public void SetLiked(PostItem post, bool isLiked)
        {
            if (post == null)
            {
                return;
            }
            lock (_syncLock)
            {
                using (SQLiteConnection conn = new SQLiteConnection(_connectionString))
                {
                    conn.Open();
                    using (SQLiteCommand cmd = conn.CreateCommand())
                    {
                        if (isLiked)
                        {
                            cmd.CommandText = @"
INSERT OR REPLACE INTO LikedPosts
(Id, Owner, Tags, PreviewUrl, FileUrl, Rating, Width, Height, Score, IsVideo, CreatedAtText, FileSizeBytes, LikedUtc)
VALUES
(@Id, @Owner, @Tags, @PreviewUrl, @FileUrl, @Rating, @Width, @Height, @Score, @IsVideo, @CreatedAtText, @FileSizeBytes, @LikedUtc);";
                            cmd.Parameters.AddWithValue("@Id", post.Id);
                            cmd.Parameters.AddWithValue("@Owner", post.Owner ?? string.Empty);
                            cmd.Parameters.AddWithValue("@Tags", post.Tags ?? string.Empty);
                            cmd.Parameters.AddWithValue("@PreviewUrl", post.PreviewUrl ?? string.Empty);
                            cmd.Parameters.AddWithValue("@FileUrl", post.FileUrl ?? string.Empty);
                            cmd.Parameters.AddWithValue("@Rating", post.Rating ?? "general");
                            cmd.Parameters.AddWithValue("@Width", post.Width);
                            cmd.Parameters.AddWithValue("@Height", post.Height);
                            cmd.Parameters.AddWithValue("@Score", post.Score);
                            cmd.Parameters.AddWithValue("@IsVideo", post.IsVideo ? 1 : 0);
                            cmd.Parameters.AddWithValue("@CreatedAtText", post.CreatedAtText ?? string.Empty);
                            cmd.Parameters.AddWithValue("@FileSizeBytes", post.FileSizeBytes);
                            cmd.Parameters.AddWithValue("@LikedUtc", DateTime.UtcNow.ToString("o"));
                        }
                        else
                        {
                            cmd.CommandText = "DELETE FROM LikedPosts WHERE Id = @Id;";
                            cmd.Parameters.AddWithValue("@Id", post.Id);
                        }
                        cmd.ExecuteNonQuery();
                    }
                }
            }
        }

        public HashSet<long> GetHistoryIds()
        {
            HashSet<long> ids = new HashSet<long>();
            lock (_syncLock)
            {
                using (SQLiteConnection conn = new SQLiteConnection(_connectionString))
                {
                    conn.Open();
                    using (SQLiteCommand cmd = new SQLiteCommand("SELECT Id FROM HistoryIds;", conn))
                    using (SQLiteDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            ids.Add(reader.GetInt64(0));
                        }
                    }
                }
            }
            return ids;
        }

        public void AddHistoryIds(IEnumerable<long> postIds)
        {
            if (postIds == null)
            {
                return;
            }
            lock (_syncLock)
            {
                using (SQLiteConnection conn = new SQLiteConnection(_connectionString))
                {
                    conn.Open();
                    using (SQLiteTransaction tx = conn.BeginTransaction())
                    using (SQLiteCommand cmd = conn.CreateCommand())
                    {
                        cmd.Transaction = tx;
                        cmd.CommandText = "INSERT OR IGNORE INTO HistoryIds (Id, SeenUtc) VALUES (@Id, @SeenUtc);";
                        SQLiteParameter idParam = cmd.Parameters.Add("@Id", System.Data.DbType.Int64);
                        SQLiteParameter utcParam = cmd.Parameters.Add("@SeenUtc", System.Data.DbType.String);
                        string now = DateTime.UtcNow.ToString("o");
                        foreach (long id in postIds)
                        {
                            idParam.Value = id;
                            utcParam.Value = now;
                            cmd.ExecuteNonQuery();
                        }
                        tx.Commit();
                    }
                }
            }
        }

        public void ClearHistoryIds()
        {
            lock (_syncLock)
            {
                using (SQLiteConnection conn = new SQLiteConnection(_connectionString))
                {
                    conn.Open();
                    using (SQLiteCommand cmd = new SQLiteCommand("DELETE FROM HistoryIds;", conn))
                    {
                        cmd.ExecuteNonQuery();
                    }
                }
            }
        }

        public HashSet<long> GetViewedIds()
        {
            HashSet<long> ids = new HashSet<long>();
            lock (_syncLock)
            {
                using (SQLiteConnection conn = new SQLiteConnection(_connectionString))
                {
                    conn.Open();
                    using (SQLiteCommand cmd = new SQLiteCommand("SELECT Id FROM ViewedIds;", conn))
                    using (SQLiteDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            ids.Add(reader.GetInt64(0));
                        }
                    }
                }
            }
            return ids;
        }

        public void MarkViewed(long postId)
        {
            if (postId <= 0)
            {
                return;
            }
            lock (_syncLock)
            {
                using (SQLiteConnection conn = new SQLiteConnection(_connectionString))
                {
                    conn.Open();
                    using (SQLiteCommand cmd = conn.CreateCommand())
                    {
                        cmd.CommandText = "INSERT OR REPLACE INTO ViewedIds (Id, ViewedUtc) VALUES (@Id, @ViewedUtc);";
                        cmd.Parameters.AddWithValue("@Id", postId);
                        cmd.Parameters.AddWithValue("@ViewedUtc", DateTime.UtcNow.ToString("o"));
                        cmd.ExecuteNonQuery();
                    }
                }
            }
        }

        public List<PostItem> GetDownloadedPosts()
        {
            List<PostItem> result = new List<PostItem>();
            lock (_syncLock)
            {
                using (SQLiteConnection conn = new SQLiteConnection(_connectionString))
                {
                    conn.Open();
                    using (SQLiteCommand cmd = new SQLiteCommand(
                        "SELECT Id, Owner, Tags, PreviewUrl, FileUrl, LocalPath, Rating, Width, Height, Score, IsVideo, CreatedAtText, FileSizeBytes FROM DownloadedPosts ORDER BY DownloadedUtc DESC;",
                        conn))
                    using (SQLiteDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            PostItem item = new PostItem
                            {
                                Id = reader.GetInt64(0),
                                Owner = reader.GetString(1),
                                Tags = reader.GetString(2),
                                PreviewUrl = reader.GetString(3),
                                FileUrl = reader.GetString(4),
                                LocalPath = reader.GetString(5),
                                Rating = reader.GetString(6),
                                Width = reader.GetInt32(7),
                                Height = reader.GetInt32(8),
                                Score = reader.GetInt32(9),
                                IsVideo = reader.GetInt32(10) == 1,
                                CreatedAtText = reader.GetString(11),
                                FileSizeBytes = reader.GetInt64(12),
                                IsDownloaded = true,
                                StatusText = "Скачано"
                            };
                            result.Add(item);
                        }
                    }
                }
            }
            return result;
        }

        public void SaveDownloadedPost(PostItem post)
        {
            if (post == null)
            {
                return;
            }
            lock (_syncLock)
            {
                using (SQLiteConnection conn = new SQLiteConnection(_connectionString))
                {
                    conn.Open();
                    using (SQLiteCommand cmd = conn.CreateCommand())
                    {
                        cmd.CommandText = @"
INSERT OR REPLACE INTO DownloadedPosts
(Id, Owner, Tags, PreviewUrl, FileUrl, LocalPath, Rating, Width, Height, Score, IsVideo, CreatedAtText, FileSizeBytes, DownloadedUtc)
VALUES
(@Id, @Owner, @Tags, @PreviewUrl, @FileUrl, @LocalPath, @Rating, @Width, @Height, @Score, @IsVideo, @CreatedAtText, @FileSizeBytes, @DownloadedUtc);";
                        cmd.Parameters.AddWithValue("@Id", post.Id);
                        cmd.Parameters.AddWithValue("@Owner", post.Owner ?? string.Empty);
                        cmd.Parameters.AddWithValue("@Tags", post.Tags ?? string.Empty);
                        cmd.Parameters.AddWithValue("@PreviewUrl", post.PreviewUrl ?? string.Empty);
                        cmd.Parameters.AddWithValue("@FileUrl", post.FileUrl ?? string.Empty);
                        cmd.Parameters.AddWithValue("@LocalPath", post.LocalPath ?? string.Empty);
                        cmd.Parameters.AddWithValue("@Rating", post.Rating ?? "general");
                        cmd.Parameters.AddWithValue("@Width", post.Width);
                        cmd.Parameters.AddWithValue("@Height", post.Height);
                        cmd.Parameters.AddWithValue("@Score", post.Score);
                        cmd.Parameters.AddWithValue("@IsVideo", post.IsVideo ? 1 : 0);
                        cmd.Parameters.AddWithValue("@CreatedAtText", post.CreatedAtText ?? string.Empty);
                        cmd.Parameters.AddWithValue("@FileSizeBytes", post.FileSizeBytes);
                        cmd.Parameters.AddWithValue("@DownloadedUtc", DateTime.UtcNow.ToString("o"));
                        cmd.ExecuteNonQuery();
                    }
                }
            }
        }

        public void DeleteDownloadedPost(long postId)
        {
            lock (_syncLock)
            {
                using (SQLiteConnection conn = new SQLiteConnection(_connectionString))
                {
                    conn.Open();
                    using (SQLiteCommand cmd = new SQLiteCommand("DELETE FROM DownloadedPosts WHERE Id = @Id;", conn))
                    {
                        cmd.Parameters.AddWithValue("@Id", postId);
                        cmd.ExecuteNonQuery();
                    }
                }
            }
        }

        public int DeleteMissingDownloadedPosts()
        {
            List<PostItem> all = GetDownloadedPosts();
            List<long> missingIds = new List<long>();
            foreach (PostItem item in all)
            {
                if (string.IsNullOrWhiteSpace(item.LocalPath) || !File.Exists(item.LocalPath))
                {
                    missingIds.Add(item.Id);
                }
            }
            if (missingIds.Count == 0)
            {
                return 0;
            }
            lock (_syncLock)
            {
                using (SQLiteConnection conn = new SQLiteConnection(_connectionString))
                {
                    conn.Open();
                    using (SQLiteTransaction tx = conn.BeginTransaction())
                    using (SQLiteCommand cmd = new SQLiteCommand("DELETE FROM DownloadedPosts WHERE Id = @Id;", conn, tx))
                    {
                        SQLiteParameter p = cmd.Parameters.Add("@Id", System.Data.DbType.Int64);
                        foreach (long id in missingIds)
                        {
                            p.Value = id;
                            cmd.ExecuteNonQuery();
                        }
                        tx.Commit();
                    }
                }
            }
            return missingIds.Count;
        }

        public Dictionary<long, int> GetAllPostRatings()
        {
            Dictionary<long, int> map = new Dictionary<long, int>();
            lock (_syncLock)
            {
                using (SQLiteConnection conn = new SQLiteConnection(_connectionString))
                {
                    conn.Open();
                    using (SQLiteCommand cmd = new SQLiteCommand("SELECT Id, Stars FROM PostRatings;", conn))
                    using (SQLiteDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            map[reader.GetInt64(0)] = reader.GetInt32(1);
                        }
                    }
                }
            }
            return map;
        }

        public void SetPostRating(long postId, int stars)
        {
            if (postId <= 0)
            {
                return;
            }
            int clamped = Math.Max(0, Math.Min(5, stars));
            lock (_syncLock)
            {
                using (SQLiteConnection conn = new SQLiteConnection(_connectionString))
                {
                    conn.Open();
                    using (SQLiteCommand cmd = conn.CreateCommand())
                    {
                        if (clamped <= 0)
                        {
                            cmd.CommandText = "DELETE FROM PostRatings WHERE Id = @Id;";
                            cmd.Parameters.AddWithValue("@Id", postId);
                        }
                        else
                        {
                            cmd.CommandText = "INSERT OR REPLACE INTO PostRatings (Id, Stars, UpdatedUtc) VALUES (@Id, @Stars, @UpdatedUtc);";
                            cmd.Parameters.AddWithValue("@Id", postId);
                            cmd.Parameters.AddWithValue("@Stars", clamped);
                            cmd.Parameters.AddWithValue("@UpdatedUtc", DateTime.UtcNow.ToString("o"));
                        }
                        cmd.ExecuteNonQuery();
                    }
                }
            }
        }

        public double GetVideoPosition(long postId)
        {
            if (postId <= 0)
            {
                return 0.0;
            }
            lock (_syncLock)
            {
                using (SQLiteConnection conn = new SQLiteConnection(_connectionString))
                {
                    conn.Open();
                    using (SQLiteCommand cmd = new SQLiteCommand("SELECT PositionSeconds FROM VideoPositions WHERE Id = @Id;", conn))
                    {
                        cmd.Parameters.AddWithValue("@Id", postId);
                        object raw = cmd.ExecuteScalar();
                        if (raw != null && raw != DBNull.Value)
                        {
                            return Convert.ToDouble(raw);
                        }
                    }
                }
            }
            return 0.0;
        }

        public void SaveVideoPosition(long postId, double seconds)
        {
            if (postId <= 0)
            {
                return;
            }
            lock (_syncLock)
            {
                using (SQLiteConnection conn = new SQLiteConnection(_connectionString))
                {
                    conn.Open();
                    using (SQLiteCommand cmd = conn.CreateCommand())
                    {
                        if (seconds < 1.0)
                        {
                            cmd.CommandText = "DELETE FROM VideoPositions WHERE Id = @Id;";
                            cmd.Parameters.AddWithValue("@Id", postId);
                        }
                        else
                        {
                            cmd.CommandText = "INSERT OR REPLACE INTO VideoPositions (Id, PositionSeconds, UpdatedUtc) VALUES (@Id, @Pos, @UpdatedUtc);";
                            cmd.Parameters.AddWithValue("@Id", postId);
                            cmd.Parameters.AddWithValue("@Pos", seconds);
                            cmd.Parameters.AddWithValue("@UpdatedUtc", DateTime.UtcNow.ToString("o"));
                        }
                        cmd.ExecuteNonQuery();
                    }
                }
            }
        }

        public void RestoreHistoryIds(IEnumerable<long> postIds)
        {
            AddHistoryIds(postIds);
        }

        public string BuildLibraryStatsSummary()
        {
            List<PostItem> liked = GetLikedPosts();
            List<PostItem> saved = GetDownloadedPosts();
            HashSet<long> viewed = GetViewedIds();
            Dictionary<long, int> ratings = GetAllPostRatings();

            int savedPhotos = 0;
            int savedVideos = 0;
            long totalBytes = 0;
            foreach (PostItem p in saved)
            {
                if (p.IsVideo)
                {
                    savedVideos++;
                }
                else
                {
                    savedPhotos++;
                }
                totalBytes += p.FileSizeBytes;
            }

            Dictionary<string, int> owners = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, int> tags = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (PostItem p in liked)
            {
                if (!string.IsNullOrWhiteSpace(p.Owner))
                {
                    int c;
                    owners.TryGetValue(p.Owner, out c);
                    owners[p.Owner] = c + 1;
                }
                foreach (string t in p.TagList)
                {
                    if (t.Length < 2)
                    {
                        continue;
                    }
                    int c;
                    tags.TryGetValue(t, out c);
                    tags[t] = c + 1;
                }
            }

            string topOwner = "—";
            int topOwnerCount = 0;
            foreach (KeyValuePair<string, int> kv in owners)
            {
                if (kv.Value > topOwnerCount)
                {
                    topOwner = kv.Key;
                    topOwnerCount = kv.Value;
                }
            }

            string topTag = "—";
            int topTagCount = 0;
            foreach (KeyValuePair<string, int> kv in tags)
            {
                if (kv.Value > topTagCount)
                {
                    topTag = kv.Key;
                    topTagCount = kv.Value;
                }
            }

            double avgStars = 0.0;
            if (ratings.Count > 0)
            {
                double sum = 0.0;
                foreach (int s in ratings.Values)
                {
                    sum += s;
                }
                avgStars = sum / ratings.Count;
            }

            return "Лайков: " + liked.Count +
                   " · Скачано: " + saved.Count + " (" + savedPhotos + " фото / " + savedVideos + " видео, " + MediaCacheService.FormatBytes(totalBytes) + ")" +
                   " · Просмотрено: " + viewed.Count +
                   "\nТоп автор: " + topOwner +
                   " · Любимый тег: " + topTag +
                   " · Средняя оценка: " + (ratings.Count > 0 ? avgStars.ToString("0.0") + "★" : "—");
        }

        public List<PostItem> GetPinnedPosts()
        {
            List<PostItem> result = new List<PostItem>();
            lock (_syncLock)
            {
                using (SQLiteConnection conn = new SQLiteConnection(_connectionString))
                {
                    conn.Open();
                    using (SQLiteCommand cmd = new SQLiteCommand(
                        "SELECT Id, Owner, Tags, PreviewUrl, FileUrl, LocalPath, Rating, Width, Height, Score, IsVideo, CreatedAtText, FileSizeBytes, IsPinned, PinnedUtc FROM PinnedPosts WHERE IsPinned = 1 ORDER BY PinnedUtc DESC;",
                        conn))
                    using (SQLiteDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            PostItem item = new PostItem
                            {
                                Id = reader.GetInt64(0),
                                Owner = reader.GetString(1),
                                Tags = reader.GetString(2),
                                PreviewUrl = reader.GetString(3),
                                FileUrl = reader.GetString(4),
                                LocalPath = reader.GetString(5),
                                Rating = reader.GetString(6),
                                Width = reader.GetInt32(7),
                                Height = reader.GetInt32(8),
                                Score = reader.GetInt32(9),
                                IsVideo = reader.GetInt32(10) == 1,
                                CreatedAtText = reader.GetString(11),
                                FileSizeBytes = reader.GetInt64(12),
                                IsPinned = reader.GetInt32(13) == 1,
                                PinnedUtc = reader.GetString(14),
                                StatusText = "Закреплено"
                            };
                            result.Add(item);
                        }
                    }
                }
            }
            return result;
        }

        public Dictionary<long, string> GetPinnedDates()
        {
            Dictionary<long, string> result = new Dictionary<long, string>();
            lock (_syncLock)
            {
                using (SQLiteConnection conn = new SQLiteConnection(_connectionString))
                {
                    conn.Open();
                    using (SQLiteCommand cmd = new SQLiteCommand(
                        "SELECT Id, PinnedUtc FROM PinnedPosts WHERE IsPinned = 1;",
                        conn))
                    using (SQLiteDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            result[reader.GetInt64(0)] = reader.GetString(1);
                        }
                    }
                }
            }
            return result;
        }

        public void SetPinned(PostItem post, bool isPinned)
        {
            if (post == null)
            {
                return;
            }
            string pinnedUtc = isPinned ? DateTime.UtcNow.ToString("o") : string.Empty;
            lock (_syncLock)
            {
                using (SQLiteConnection conn = new SQLiteConnection(_connectionString))
                {
                    conn.Open();
                    using (SQLiteCommand cmd = conn.CreateCommand())
                    {
                        if (isPinned)
                        {
                            cmd.CommandText = @"
INSERT OR REPLACE INTO PinnedPosts
(Id, Owner, Tags, PreviewUrl, FileUrl, LocalPath, Rating, Width, Height, Score, IsVideo, CreatedAtText, FileSizeBytes, IsPinned, PinnedUtc)
VALUES
(@Id, @Owner, @Tags, @PreviewUrl, @FileUrl, @LocalPath, @Rating, @Width, @Height, @Score, @IsVideo, @CreatedAtText, @FileSizeBytes, 1, @PinnedUtc);";
                            cmd.Parameters.AddWithValue("@Id", post.Id);
                            cmd.Parameters.AddWithValue("@Owner", post.Owner ?? string.Empty);
                            cmd.Parameters.AddWithValue("@Tags", post.Tags ?? string.Empty);
                            cmd.Parameters.AddWithValue("@PreviewUrl", post.PreviewUrl ?? string.Empty);
                            cmd.Parameters.AddWithValue("@FileUrl", post.FileUrl ?? string.Empty);
                            cmd.Parameters.AddWithValue("@LocalPath", post.LocalPath ?? string.Empty);
                            cmd.Parameters.AddWithValue("@Rating", post.Rating ?? "general");
                            cmd.Parameters.AddWithValue("@Width", post.Width);
                            cmd.Parameters.AddWithValue("@Height", post.Height);
                            cmd.Parameters.AddWithValue("@Score", post.Score);
                            cmd.Parameters.AddWithValue("@IsVideo", post.IsVideo ? 1 : 0);
                            cmd.Parameters.AddWithValue("@CreatedAtText", post.CreatedAtText ?? string.Empty);
                            cmd.Parameters.AddWithValue("@FileSizeBytes", post.FileSizeBytes);
                            cmd.Parameters.AddWithValue("@PinnedUtc", pinnedUtc);
                        }
                        else
                        {
                            cmd.CommandText = "DELETE FROM PinnedPosts WHERE Id = @Id;";
                            cmd.Parameters.AddWithValue("@Id", post.Id);
                        }
                        cmd.ExecuteNonQuery();
                    }
                }
            }
            post.IsPinned = isPinned;
            post.PinnedUtc = pinnedUtc;
        }

        public void Dispose()
        {
        }
    }
}
