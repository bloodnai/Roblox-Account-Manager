using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace AccountManager
{
    public class Account
    {
        public long UserId { get; set; }
        public string Username { get; set; }
        public string Password { get; set; }
        public string Description { get; set; }
        public string Cookie { get; set; }
    }

    // The whole file is encrypted with Windows DPAPI: only this Windows user on this PC can read it.
    public static class Store
    {
        public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AccountManagerNew");
        private static readonly string FilePath = Path.Combine(Folder, "accounts.dat");

        public static List<Account> Load()
        {
            if (!File.Exists(FilePath)) return new List<Account>();
            var data = ProtectedData.Unprotect(File.ReadAllBytes(FilePath), null, DataProtectionScope.CurrentUser);
            return new JavaScriptSerializer().Deserialize<List<Account>>(Encoding.UTF8.GetString(data));
        }

        public static void Save(List<Account> accounts)
        {
            Directory.CreateDirectory(Folder);
            var data = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(accounts));
            File.WriteAllBytes(FilePath + ".tmp", ProtectedData.Protect(data, null, DataProtectionScope.CurrentUser));
            if (File.Exists(FilePath)) File.Replace(FilePath + ".tmp", FilePath, null);
            else File.Move(FilePath + ".tmp", FilePath);
        }
    }

    public static class Roblox
    {
        private static readonly HttpClient Http = new HttpClient(new HttpClientHandler { UseCookies = false });

        private static HttpRequestMessage Request(HttpMethod method, string url, string cookie, string json = null)
        {
            var r = new HttpRequestMessage(method, url);
            if (cookie != null) r.Headers.Add("Cookie", ".ROBLOSECURITY=" + cookie);
            r.Headers.Referrer = new Uri("https://www.roblox.com/");
            if (json != null) r.Content = new StringContent(json, Encoding.UTF8, "application/json");
            return r;
        }

        private static async Task<Dictionary<string, object>> Json(HttpRequestMessage request)
        {
            var response = await Http.SendAsync(request);
            response.EnsureSuccessStatusCode();
            return new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(await response.Content.ReadAsStringAsync());
        }

        public static async Task<Account> WhoAmI(string cookie)
        {
            var me = await Json(Request(HttpMethod.Get, "https://users.roblox.com/v1/users/authenticated", cookie));
            return new Account { UserId = Convert.ToInt64(me["id"]), Username = (string)me["name"], Cookie = cookie };
        }

        private static async Task<long> UserId(string name)
        {
            var body = new JavaScriptSerializer().Serialize(new { usernames = new[] { name }, excludeBannedUsers = true });
            var result = await Json(Request(HttpMethod.Post, "https://users.roblox.com/v1/usernames/users", null, body));
            var first = ((System.Collections.ArrayList)result["data"]).Cast<Dictionary<string, object>>().FirstOrDefault();
            if (first == null) throw new Exception($"No user called {name}.");
            return Convert.ToInt64(first["id"]);
        }

        private static async Task<string> Ticket(string cookie)
        {
            const string url = "https://auth.roblox.com/v1/authentication-ticket/";
            var response = await Http.SendAsync(Request(HttpMethod.Post, url, cookie, ""));
            if (response.Headers.TryGetValues("x-csrf-token", out var token))
            {
                var retry = Request(HttpMethod.Post, url, cookie, "");
                retry.Headers.Add("X-CSRF-TOKEN", token.First());
                response = await Http.SendAsync(retry);
            }
            if (response.Headers.TryGetValues("rbx-authentication-ticket", out var ticket)) return ticket.First();
            throw new Exception($"Roblox refused the login ({(int)response.StatusCode}). Add the account again with +.");
        }

        public static async Task Launch(Account account, string joinUsername)
        {
            var mode = "app";
            var place = "";
            if (joinUsername != null)
            {
                var id = await UserId(joinUsername);
                mode = "play";
                place = "+placelauncherurl:" + Uri.EscapeDataString($"https://assetgame.roblox.com/game/PlaceLauncher.ashx?request=RequestFollowUser&userId={id}");
            }
            var ticket = await Ticket(account.Cookie);
            var tracker = new Random().Next(500000, 600000).ToString() + new Random().Next(10000, 90000);
            var uri = $"roblox-player:1+launchmode:{mode}+gameinfo:{ticket}+launchtime:{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}{place}+browsertrackerid:{tracker}+robloxLocale:en_us+gameLocale:en_us";
            // Windows opens this with whatever is registered for Roblox links
            Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
        }
    }
}
