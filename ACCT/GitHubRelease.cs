using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace AliceSoftCharacterCompletionTracker
{
    internal sealed class GitHubRelease
    {
        private const string Repository = "BeholdTheBiscuit/ACCT-Alicesoft-Character-Completion-Tracker";
        private const string Releases = "https://github.com/" + Repository + "/releases/";
        internal static readonly Version InstalledVersion = Version.Parse(typeof(GitHubRelease).Assembly.GetName().Version.ToString(3));

        internal Version Version { get; }
        internal string PageUrl => Releases + "tag/v" + Version;
        internal string PackageName { get; private set; }
        internal string DownloadUrl => Releases + "download/v" + Version + "/" + PackageName;
        internal string Digest { get; private set; }
        internal long PackageSize { get; private set; }

        private GitHubRelease(Version version) => Version = version;

        internal static GitHubRelease WithPackage(Version version, string name, string digest, long size)
        {
            if (name != $"ACCT-{version}.zip" && (version.Build != 0 || name != $"ACCT-{version.ToString(2)}.zip")) return null;
            if (size <= 0 || size > 512L * 1024 * 1024 || digest?.Length != 64) return null;
            foreach (char digit in digest)
                if (!Uri.IsHexDigit(digit)) return null;
            return new GitHubRelease(version) { PackageName = name, Digest = digest, PackageSize = size };
        }

        internal static async Task<GitHubRelease> CheckAsync(HttpClient client)
        {
            using (var request = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/repos/" + Repository + "/releases/latest"))
            {
                request.Headers.UserAgent.ParseAdd("ACCT/" + InstalledVersion);
                request.Headers.Accept.ParseAdd("application/vnd.github+json");
                try
                {
                    using (var response = await client.SendAsync(request).ConfigureAwait(false))
                    {
                        if (!response.IsSuccessStatusCode || response.Content == null) return null;
                        return Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
                    }
                }
                catch (HttpRequestException) { return null; }
                catch (TaskCanceledException) { return null; }
            }
        }

        internal static GitHubRelease Parse(string json)
        {
            try
            {
                var release = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
                if (release == null || !Equals(Get(release, "draft"), false) || !Equals(Get(release, "prerelease"), false) ||
                    !(Get(release, "tag_name") is string tag) || tag.Length < 2 || tag[0] != 'v' ||
                    !Version.TryParse(tag.Substring(1), out var version) || version.Build < 0 || version.Revision >= 0 ||
                    tag != "v" + version) return null;

                if (Get(release, "assets") is object[] assets)
                {
                    foreach (var item in assets)
                    {
                        if (!(item is Dictionary<string, object> asset) || !Equals(Get(asset, "state"), "uploaded") ||
                            !(Get(asset, "digest") is string digest) || !digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) ||
                            !(Get(asset, "size") is int size)) continue;
                        var candidate = WithPackage(version, Get(asset, "name") as string, digest.Substring(7), size);
                        if (candidate != null && Equals(Get(asset, "browser_download_url"), candidate.DownloadUrl)) return candidate;
                    }
                }
                // A stable release without a verifiable portable ZIP is still available in the browser.
                return new GitHubRelease(version);
            }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
        }

        private static object Get(Dictionary<string, object> values, string name) =>
            values.TryGetValue(name, out object value) ? value : null;
    }
}
