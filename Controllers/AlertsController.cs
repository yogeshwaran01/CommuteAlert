using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CommuteAlert.Models;
using System.Text.Json;
using System.Threading.Tasks;

namespace CommuteAlert.Controllers
{
    /// <summary>
    /// API endpoints managing subscription registrations and Web Push credentials.
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class AlertsController : ControllerBase
    {
        private readonly AlertDbContext _context;
        private readonly IWebPushService _webPushService;

        /// <summary>
        /// Initializes a new instance of the <see cref="AlertsController"/> class.
        /// </summary>
        /// <param name="context">The database context.</param>
        /// <param name="webPushService">The Web Push service.</param>
        public AlertsController(AlertDbContext context, IWebPushService webPushService)
        {
            _context = context;
            _webPushService = webPushService;
        }

        /// <summary>
        /// Retrieves the public VAPID key used for push notification subscription encryption on the client.
        /// </summary>
        /// <returns>Public VAPID key.</returns>
        [HttpGet("vapid-public-key")]
        public IActionResult GetVapidPublicKey()
        {
            var key = _webPushService.GetPublicKey();
            return Ok(new { publicKey = key });
        }

        /// <summary>
        /// Saves a new alert subscription or updates an existing one for a user.
        /// </summary>
        /// <param name="subscription">The subscription details.</param>
        /// <returns>The created subscription record.</returns>
        [HttpPost("subscribe")]
        public async Task<IActionResult> Subscribe([FromBody] AlertSubscription subscription)
        {
            if (subscription == null)
            {
                return BadRequest("Invalid subscription data.");
            }

            // Remove existing alert config for the same route, stop, and vehicle for this user to avoid duplicates
            var existing = await _context.Subscriptions
                .FirstOrDefaultAsync(s => 
                    s.UserId == subscription.UserId && 
                    s.RouteId == subscription.RouteId && 
                    s.StopId == subscription.StopId &&
                    s.Direction == subscription.Direction &&
                    s.VehicleNumber == subscription.VehicleNumber
                );

            if (existing != null)
            {
                _context.Subscriptions.Remove(existing);
            }

            _context.Subscriptions.Add(subscription);
            await _context.SaveChangesAsync();

            return Ok(subscription);
        }

        /// <summary>
        /// Lists all subscriptions configured by a user.
        /// </summary>
        /// <param name="userId">The ID of the user.</param>
        /// <returns>List of subscriptions.</returns>
        [HttpGet]
        public async Task<IActionResult> GetSubscriptions([FromQuery] string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return BadRequest("UserId query parameter is required.");
            }

            var list = await _context.Subscriptions
                .Where(s => s.UserId == userId)
                .ToListAsync();

            return Ok(list);
        }

        /// <summary>
        /// Cancels and deletes an alert subscription.
        /// </summary>
        /// <param name="id">The subscription record ID.</param>
        /// <returns>OK on successful deletion.</returns>
        [HttpDelete("{id}")]
        public async Task<IActionResult> Unsubscribe(int id)
        {
            var subscription = await _context.Subscriptions.FindAsync(id);
            if (subscription == null)
            {
                return NotFound($"Subscription with ID {id} not found.");
            }

            _context.Subscriptions.Remove(subscription);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Unsubscribed successfully." });
        }

        /// <summary>
        /// Endpoint to force send a test push notification to verify browser connectivity and prompt displays.
        /// </summary>
        [HttpPost("test-push")]
        public async Task<IActionResult> TestPush([FromBody] TestPushRequest request)
        {
            if (request == null || string.IsNullOrEmpty(request.Endpoint))
            {
                return BadRequest("Invalid push details.");
            }

            var alertPayload = new
            {
                title = "CommuteAlert connection test",
                body = "Congratulations! Your browser is connected to the alert engine.",
                url = "/index.html",
                tag = "test-alert",
                timestamp = System.DateTime.UtcNow
            };

            string payloadJson = JsonSerializer.Serialize(alertPayload);

            await _webPushService.SendNotificationAsync(
                request.Endpoint, 
                request.P256dh, 
                request.Auth, 
                payloadJson
            );

            return Ok(new { message = "Test notification sent successfully." });
        }
    }

    /// <summary>
    /// Payload request for test pushes.
    /// </summary>
    public class TestPushRequest
    {
        public string Endpoint { get; set; } = string.Empty;
        public string P256dh { get; set; } = string.Empty;
        public string Auth { get; set; } = string.Empty;
    }
}
