using System;
using System.Net.Http;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace AccountManager
{
    public static class UpdateCheck
    {
        public const string ReleasesPage = "https://github.com/bloodnai/Roblox-Account-Manager/releases/latest";
        private const string Api = "https://api.github.com/repos/bloodnai/Roblox-Account-Manager/releases/latest";

        // Set by <Version> in the .csproj
        public static Version Current
        {
            get { var v = Assembly.GetExecutingAssembly().GetName().Version; return new Version(v.Major, v.Minor, v.Build); }
        }

        // The newest released version, or null if it couldn't be checked.
        public static async Task<Version> Latest()
        {
            try
            {
                using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) })
                {
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("RobloxAccountManager");
                    var json = await http.GetStringAsync(Api);
                    var tag = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"v?(\\d+\\.\\d+\\.\\d+)\"");
                    return tag.Success ? new Version(tag.Groups[1].Value) : null;
                }
            }
            catch { return null; }   // offline, rate limited, etc.
        }
    }
}
