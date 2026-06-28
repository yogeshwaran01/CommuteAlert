using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.EntityFrameworkCore;
using CommuteAlert.Models;

namespace CommuteAlert
{
    /// <summary>
    /// Background hosted service that scans active subscriptions, evaluates live bus proximity, 
    /// and delivers native Web Push alerts at scheduled commute intervals.
    /// </summary>
    public class CommuteAlertEngine : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IWebPushService _webPushService;

        /// <summary>
        /// Initializes a new instance of the <see cref="CommuteAlertEngine"/> class.
        /// </summary>
        /// <param name="scopeFactory">Scope factory to resolve scoped DbContext and services.</param>
        /// <param name="webPushService">Web Push service to trigger push notifications.</param>
        public CommuteAlertEngine(IServiceScopeFactory scopeFactory, IWebPushService webPushService)
        {
            _scopeFactory = scopeFactory;
            _webPushService = webPushService;
        }

        /// <inheritdoc />
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            Console.WriteLine("Commute Alert Engine started in background.");

            // Ensure database is created on startup (eliminates migration setup overhead)
            using (var startupScope = _scopeFactory.CreateScope())
            {
                var dbContext = startupScope.ServiceProvider.GetRequiredService<AlertDbContext>();
                await dbContext.Database.EnsureCreatedAsync(stoppingToken);
            }

            // Run a periodic cycle every 20 seconds for high-precision live tracking
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(20));

            while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await ProcessActiveAlertsAsync(stoppingToken);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Exception in CommuteAlertEngine cycle: {ex.Message}");
                }
            }
        }

        private async Task ProcessActiveAlertsAsync(CancellationToken stoppingToken)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AlertDbContext>();
            var fetcher = scope.ServiceProvider.GetRequiredService<IMTCFetcher>();

            // Clean up logs older than 24 hours to keep the database size small
            var logCutoff = DateTime.UtcNow.AddDays(-1);
            var oldLogs = await db.NotificationLogs.Where(l => l.NotifiedAt < logCutoff).ToListAsync(stoppingToken);
            if (oldLogs.Any())
            {
                db.NotificationLogs.RemoveRange(oldLogs);
                await db.SaveChangesAsync(stoppingToken);
            }

            // Get current local time (formatted as HH:mm) for commute window matching
            var nowStr = DateTime.Now.ToString("HH:mm");
            if (!TimeOnly.TryParse(nowStr, out var currentLocalTime))
            {
                return;
            }

            // Fetch all enabled subscriptions from the database
            var allSubscriptions = await db.Subscriptions
                .Where(s => s.Enabled)
                .ToListAsync(stoppingToken);

            var activeSubscriptions = new List<AlertSubscription>();

            // Filter subscriptions whose commute windows overlap the current time (specific bus alerts bypass this check)
            foreach (var sub in allSubscriptions)
            {
                if (sub.IsSingleUse)
                {
                    activeSubscriptions.Add(sub);
                    continue;
                }

                if (TimeOnly.TryParse(sub.CommuteWindowStart, out var start) && 
                    TimeOnly.TryParse(sub.CommuteWindowEnd, out var end))
                {
                    bool isInsideWindow;
                    if (start <= end)
                    {
                        isInsideWindow = currentLocalTime >= start && currentLocalTime <= end;
                    }
                    else
                    {
                        // Handles window spanning midnight (e.g. 23:00 to 01:00)
                        isInsideWindow = currentLocalTime >= start || currentLocalTime <= end;
                    }

                    if (isInsideWindow)
                    {
                        activeSubscriptions.Add(sub);
                    }
                }
            }

            if (!activeSubscriptions.Any())
            {
                return;
            }

            // Scale Optimization: Group active subscriptions by Route ID to fetch MTC API only once per route.
            var groupedSubscriptions = activeSubscriptions.GroupBy(s => s.RouteId);

            // Fetch details for all unique active routes in parallel
            var fetchTasks = groupedSubscriptions.Select(async group =>
            {
                var routeDetails = await fetcher.GetRouteDetailsAsync(group.Key);
                return new { RouteId = group.Key, Details = routeDetails, Subs = group.ToList() };
            });

            var fetchedRouteResults = await Task.WhenAll(fetchTasks);

            foreach (var routeResult in fetchedRouteResults)
            {
                var details = routeResult.Details;
                if (details == null) continue;

                foreach (var sub in routeResult.Subs)
                {
                    // Select stop sequence list for the configured direction
                    var stops = sub.Direction.Equals("Up", StringComparison.OrdinalIgnoreCase) 
                        ? details.Up?.Data 
                        : details.Down?.Data;

                    if (stops == null || !stops.Any()) continue;

                    // Locate index of configured target stop
                    int targetStopIdx = stops.FindIndex(s => s.StationId == sub.StopId);
                    if (targetStopIdx == -1) continue;

                    // Fetch list of active vehicles running in this direction by scanning all stops in sequence
                    var vehicles = new List<VehicleDetail>();
                    foreach (var stop in stops)
                    {
                        if (stop.VehicleDetails != null)
                        {
                            foreach (var v in stop.VehicleDetails)
                            {
                                if (!vehicles.Any(ev => ev.VehicleNumber == v.VehicleNumber))
                                {
                                    vehicles.Add(v);
                                }
                            }
                        }
                    }

                    // Create station ID index mapping for quick sequence distance calculation
                    var stationToIndex = new Dictionary<int, int>();
                    for (int i = 0; i < stops.Count; i++)
                    {
                        stationToIndex[stops[i].StationId] = i;
                    }

                    foreach (var vehicle in vehicles)
                    {
                        // 1. Specific Vehicle Filter: if configured for a specific plate number, skip other vehicles
                        if (!string.IsNullOrEmpty(sub.VehicleNumber) && 
                            !vehicle.VehicleNumber.Equals(sub.VehicleNumber, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        if (stationToIndex.TryGetValue(vehicle.CurrentLocationId, out int vehicleStopIdx))
                        {
                            // Trigger check: is the vehicle approaching the boarding stop?
                            if (vehicleStopIdx <= targetStopIdx)
                            {
                                int stopsAway = targetStopIdx - vehicleStopIdx;
                                bool shouldTrigger = false;
                                string notificationBody = string.Empty;
                                int etaMinutes = stopsAway * 3; // Estimate 3 minutes per stop

                                if (sub.TriggerType.Equals("Time", StringComparison.OrdinalIgnoreCase))
                                {
                                    int threshold = sub.MinutesThreshold ?? 10;
                                    shouldTrigger = etaMinutes <= threshold;
                                    notificationBody = $"⏰ Bus {sub.RouteNo} ({vehicle.VehicleNumber}) is approximately {etaMinutes} minutes away from {sub.StopName}.";
                                }
                                else // Stops-based
                                {
                                    shouldTrigger = stopsAway <= sub.StopsAwayThreshold;
                                    if (stopsAway == 0)
                                    {
                                        notificationBody = $"🚌 Bus {sub.RouteNo} ({vehicle.VehicleNumber}) has reached your stop {sub.StopName}!";
                                    }
                                    else
                                    {
                                        notificationBody = $"🚌 Bus {sub.RouteNo} is now {stopsAway} stops away from {sub.StopName}. Leave now!";
                                    }
                                }

                                if (shouldTrigger)
                                {
                                    // Check duplicate notification log to avoid duplicate pushes (only for recurring alerts)
                                    bool alreadyNotified = false;
                                    if (!sub.IsSingleUse)
                                    {
                                        alreadyNotified = await db.NotificationLogs.AnyAsync(l => 
                                            l.SubscriptionId == sub.Id && 
                                            l.VehicleNumber == vehicle.VehicleNumber, 
                                            stoppingToken
                                        );
                                    }

                                    if (!alreadyNotified)
                                    {
                                        // Package and send native Web Push notification payload
                                        var alertPayload = new
                                        {
                                            title = $"MTC Alert: Route {sub.RouteNo}",
                                            body = notificationBody,
                                            url = $"/index.html?track={vehicle.VehicleId}",
                                            tag = $"alert-{sub.Id}",
                                            timestamp = DateTime.UtcNow
                                        };

                                        string payloadJson = JsonSerializer.Serialize(alertPayload);

                                        // Deliver alert push natively to browser
                                        await _webPushService.SendNotificationAsync(
                                            sub.PushEndpoint, 
                                            sub.PushP256dh, 
                                            sub.PushAuth, 
                                            payloadJson
                                        );

                                        if (sub.IsSingleUse)
                                        {
                                            // Specific single-use alerts delete themselves after successful notification
                                            db.Subscriptions.Remove(sub);
                                        }
                                        else
                                        {
                                            // Regular alerts are logged to prevent duplicate spamming
                                            db.NotificationLogs.Add(new NotificationLog
                                            {
                                                SubscriptionId = sub.Id,
                                                VehicleNumber = vehicle.VehicleNumber,
                                                NotifiedAt = DateTime.UtcNow
                                            });
                                        }

                                        await db.SaveChangesAsync(stoppingToken);
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }
    }
}
