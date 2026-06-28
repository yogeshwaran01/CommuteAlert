using WebPush;
using Microsoft.Extensions.Configuration;
using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;

namespace CommuteAlert
{
    /// <summary>
    /// Model to serialize cached VAPID keys.
    /// </summary>
    public class VapidKeysCache
    {
        public string PublicKey { get; set; } = string.Empty;
        public string PrivateKey { get; set; } = string.Empty;
    }

    /// <summary>
    /// Contract for preparing and sending native Web Push notifications via VAPID keys.
    /// </summary>
    public interface IWebPushService
    {
        /// <summary>
        /// Gets the active public VAPID key.
        /// </summary>
        /// <returns>Base64 VAPID public key.</returns>
        string GetPublicKey();

        /// <summary>
        /// Sends a push notification to a browser subscription.
        /// </summary>
        /// <param name="endpoint">The browser push service URL.</param>
        /// <param name="p256dh">The browser's base64 public encryption key.</param>
        /// <param name="auth">The browser's base64 authentication secret.</param>
        /// <param name="payloadJson">The JSON string containing notification parameters.</param>
        /// <returns>A task representing the asynchronous send operation.</returns>
        Task SendNotificationAsync(string endpoint, string p256dh, string auth, string payloadJson);
    }

    /// <summary>
    /// Service that wraps WebPush client delivery logic.
    /// </summary>
    public class WebPushService : IWebPushService
    {
        private readonly WebPushClient _webPushClient;
        private readonly VapidDetails _vapidDetails;
        private readonly string _publicKey;

        /// <summary>
        /// Initializes a new instance of the <see cref="WebPushService"/> class.
        /// </summary>
        /// <param name="configuration">The configuration service.</param>
        public WebPushService(IConfiguration configuration)
        {
            _webPushClient = new WebPushClient();

            var subject = configuration["WebPush:Subject"] ?? "mailto:admin@commutealert.local";
            var publicKey = configuration["WebPush:PublicKey"];
            var privateKey = configuration["WebPush:PrivateKey"];

            // If VAPID keys are missing, check cache or generate them dynamically to ensure the app works immediately.
            if (string.IsNullOrEmpty(publicKey) || string.IsNullOrEmpty(privateKey))
            {
                var cacheFile = Path.Combine(AppContext.BaseDirectory, "vapid.json");
                VapidKeysCache? cachedKeys = null;

                if (File.Exists(cacheFile))
                {
                    try
                    {
                        var json = File.ReadAllText(cacheFile);
                        cachedKeys = JsonSerializer.Deserialize<VapidKeysCache>(json);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Could not read cached VAPID keys: {ex.Message}");
                    }
                }

                if (cachedKeys != null && !string.IsNullOrEmpty(cachedKeys.PublicKey) && !string.IsNullOrEmpty(cachedKeys.PrivateKey))
                {
                    _publicKey = cachedKeys.PublicKey;
                    _vapidDetails = new VapidDetails(subject, cachedKeys.PublicKey, cachedKeys.PrivateKey);
                    Console.WriteLine("Loaded persisted VAPID keys from cache.");
                }
                else
                {
                    var keys = VapidHelper.GenerateVapidKeys();
                    _publicKey = keys.PublicKey;
                    _vapidDetails = new VapidDetails(subject, keys.PublicKey, keys.PrivateKey);

                    try
                    {
                        var json = JsonSerializer.Serialize(new VapidKeysCache
                        {
                            PublicKey = keys.PublicKey,
                            PrivateKey = keys.PrivateKey
                        });
                        File.WriteAllText(cacheFile, json);
                        Console.WriteLine($"Generated and cached VAPID keys in: {cacheFile}");
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Could not save VAPID keys to cache: {ex.Message}");
                    }
                }
            }
            else
            {
                _publicKey = publicKey;
                _vapidDetails = new VapidDetails(subject, publicKey, privateKey);
            }
        }

        /// <inheritdoc />
        public string GetPublicKey() => _publicKey;

        /// <inheritdoc />
        public async Task SendNotificationAsync(string endpoint, string p256dh, string auth, string payloadJson)
        {
            var subscription = new PushSubscription(endpoint, p256dh, auth);
            try
            {
                await _webPushClient.SendNotificationAsync(subscription, payloadJson, _vapidDetails);
            }
            catch (WebPushException ex)
            {
                Console.WriteLine($"Error sending Web Push notification (HTTP {ex.StatusCode}): {ex.Message}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"General error sending Web Push notification: {ex.Message}");
            }
        }
    }
}
