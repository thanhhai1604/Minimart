using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;

namespace MiniMart.POS
{
    public sealed class PosSettings
    {
        public string PosUrl { get; set; } = string.Empty;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true
        };

        private static readonly string FolderPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MiniMart.POS");

        public static string FilePath => Path.Combine(FolderPath, "pos-settings.json");

        public static PosSettings Load()
        {
            try
            {
                if (!File.Exists(FilePath))
                {
                    return new PosSettings();
                }

                var json = File.ReadAllText(FilePath);
                return JsonSerializer.Deserialize<PosSettings>(json) ?? new PosSettings();
            }
            catch
            {
                return new PosSettings();
            }
        }

        public void Save()
        {
            Directory.CreateDirectory(FolderPath);
            var json = JsonSerializer.Serialize(this, JsonOptions);
            File.WriteAllText(FilePath, json);
        }

        public static bool TryNormalizeUrl(string? rawUrl, out string normalizedUrl)
        {
            normalizedUrl = string.Empty;
            var candidate = (rawUrl ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(candidate))
            {
                return false;
            }

            if (!candidate.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !candidate.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                candidate = "https://" + candidate;
            }

            if (!Uri.TryCreate(candidate, UriKind.Absolute, out var uri))
            {
                return false;
            }

            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            {
                return false;
            }

            normalizedUrl = uri.ToString();
            return true;
        }
    }
}