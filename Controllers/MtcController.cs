using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using CommuteAlert.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace CommuteAlert.Controllers
{
    /// <summary>
    /// Exposes endpoints to search routes, fetch stops, track live buses, trace paths, plan trips, and compute fares on the MTC Chennai transit network.
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class MtcController : ControllerBase
    {
        private readonly IMTCFetcher _mtcFetcher;
        private readonly IMemoryCache _cache;

        /// <summary>
        /// Initializes a new instance of the <see cref="MtcController"/> class.
        /// </summary>
        /// <param name="mtcFetcher">The MTC Fetcher service instance.</param>
        /// <param name="cache">The memory cache service instance.</param>
        public MtcController(IMTCFetcher mtcFetcher, IMemoryCache cache)
        {
            _mtcFetcher = mtcFetcher;
            _cache = cache;
        }

        /// <summary>
        /// Retrieves all stops for route variations matching a route code.
        /// Cached for 12 hours.
        /// </summary>
        /// <param name="routeNumber">The search route code (e.g. "21G").</param>
        /// <returns>A list of matching route variations with their stop sequences.</returns>
        [HttpGet("stops")]
        public async Task<IActionResult> GetStops([FromQuery] string routeNumber)
        {
            if (string.IsNullOrWhiteSpace(routeNumber))
            {
                return BadRequest("Route number is required.");
            }

            string cacheKey = $"stops:{routeNumber.Trim().ToLower()}";
            if (_cache.TryGetValue(cacheKey, out object? cachedResult))
            {
                return Ok(cachedResult);
            }

            var routes = await _mtcFetcher.SearchRouteAsync(routeNumber);
            if (routes == null || !routes.Any())
            {
                return NotFound($"No routes found matching '{routeNumber}'.");
            }

            var tasks = routes.Select(async route =>
            {
                var details = await _mtcFetcher.GetRouteDetailsAsync(route.RouteParentId);
                if (details == null) return null;

                var upStops = details.Up?.Data?.Select(s => new
                {
                    s.StationId,
                    s.StationName,
                    s.CenterLat,
                    s.CenterLong
                }).ToList() ?? new();

                var downStops = details.Down?.Data?.Select(s => new
                {
                    s.StationId,
                    s.StationName,
                    s.CenterLat,
                    s.CenterLong
                }).ToList() ?? new();

                return (object)new
                {
                    route.RouteParentId,
                    route.RouteNo,
                    route.RouteName,
                    route.ActiveFleets,
                    UpStops = upStops,
                    DownStops = downStops
                };
            });

            var results = await Task.WhenAll(tasks);
            var filteredResults = results.Where(r => r != null).ToList();

            // Cache the list of stops for 12 hours
            _cache.Set(cacheKey, filteredResults, TimeSpan.FromHours(12));

            return Ok(filteredResults);
        }

        /// <summary>
        /// Identifies all live buses currently approaching a given stop on a route number.
        /// Always live - never cached.
        /// </summary>
        /// <param name="routeNumber">The search route code (e.g., "21G").</param>
        /// <param name="stopName">The stop name to track arrivals for.</param>
        /// <returns>A list of approaching buses, sorted by proximity (stops away).</returns>
        [HttpGet("live-bus")]
        public async Task<IActionResult> GetLiveBus([FromQuery] string routeNumber, [FromQuery] string stopName)
        {
            if (string.IsNullOrWhiteSpace(routeNumber) || string.IsNullOrWhiteSpace(stopName))
            {
                return BadRequest("Both routeNumber and stopName are required.");
            }

            var routes = await _mtcFetcher.SearchRouteAsync(routeNumber);
            if (routes == null || !routes.Any())
            {
                return NotFound($"No routes found matching '{routeNumber}'.");
            }

            var tasks = routes.Select(async route =>
            {
                var details = await _mtcFetcher.GetRouteDetailsAsync(route.RouteParentId);
                if (details == null) return new List<ApproachingBus>();

                var list = new List<ApproachingBus>();
                if (details.Up?.Data != null && details.Up.Data.Any())
                {
                    ProcessDirection(details.Up.Data, "Up", route, stopName, list);
                }
                if (details.Down?.Data != null && details.Down.Data.Any())
                {
                    ProcessDirection(details.Down.Data, "Down", route, stopName, list);
                }
                return list;
            });

            var results = await Task.WhenAll(tasks);
            var approachingBusesList = results.SelectMany(r => r).OrderBy(b => b.StopsAway).ToList();

            return Ok(approachingBusesList);
        }

        /// <summary>
        /// Searches for bus stops matching a search text.
        /// Cached for 6 hours.
        /// </summary>
        /// <param name="name">The stop/station name to query.</param>
        /// <returns>A list of matched stops with IDs and coordinate centers.</returns>
        [HttpGet("search-stop")]
        public async Task<IActionResult> SearchStop([FromQuery] string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return BadRequest("Stop name is required.");
            }

            string cacheKey = $"search-stop:{name.Trim().ToLower()}";
            if (_cache.TryGetValue(cacheKey, out object? cachedResult))
            {
                return Ok(cachedResult);
            }

            var stops = await _mtcFetcher.FindNearbyBusStopsAsync(name);
            
            // Cache stop autocomplete queries for 6 hours
            _cache.Set(cacheKey, stops, TimeSpan.FromHours(6));

            return Ok(stops);
        }

        /// <summary>
        /// Fetches the scheduled stop log and telemetry location of a specific active vehicle.
        /// Always live - never cached.
        /// </summary>
        /// <param name="vehicleId">The unique ID of the vehicle.</param>
        /// <returns>The trip status details of the vehicle.</returns>
        [HttpGet("vehicle-trip")]
        public async Task<IActionResult> GetVehicleTrip([FromQuery] int vehicleId)
        {
            var details = await _mtcFetcher.GetVehicleTripDetailsAsync(vehicleId);
            if (details == null)
            {
                return NotFound($"No active trip details found for vehicle ID '{vehicleId}'.");
            }
            return Ok(details);
        }

        /// <summary>
        /// Plans a route journey connecting two stops.
        /// Cached for 12 hours.
        /// </summary>
        /// <param name="fromStopId">The origin stop ID.</param>
        /// <param name="toStopId">The destination stop ID.</param>
        /// <returns>A transit travel recommendations result with routes and transfer stop info.</returns>
        [HttpGet("plan-trip")]
        public async Task<IActionResult> PlanTrip([FromQuery] int fromStopId, [FromQuery] int toStopId)
        {
            string cacheKey = $"plan-trip:{fromStopId}:{toStopId}";
            if (_cache.TryGetValue(cacheKey, out object? cachedResult))
            {
                return Ok(cachedResult);
            }

            var recommendations = await _mtcFetcher.PlanTripAsync(fromStopId, toStopId);
            if (recommendations == null)
            {
                return NotFound("No travel plans could be generated for the specified stations.");
            }

            // Cache recommendations for 12 hours
            _cache.Set(cacheKey, recommendations, TimeSpan.FromHours(12));

            return Ok(recommendations);
        }

        /// <summary>
        /// Fetches the geographic path coordinate polyline for drawing route paths.
        /// Cached for 24 hours.
        /// </summary>
        /// <param name="routeId">The route parent ID.</param>
        /// <returns>A list of lat/lon coordinate markers.</returns>
        [HttpGet("route-points")]
        public async Task<IActionResult> GetRoutePoints([FromQuery] int routeId)
        {
            string cacheKey = $"route-points:{routeId}";
            if (_cache.TryGetValue(cacheKey, out object? cachedResult))
            {
                return Ok(cachedResult);
            }

            var points = await _mtcFetcher.GetRoutePointsAsync(routeId);

            // Cache coordinate lines for 24 hours
            _cache.Set(cacheKey, points, TimeSpan.FromHours(24));

            return Ok(points);
        }

        /// <summary>
        /// Calculates stop-to-stop fares.
        /// Cached for 24 hours.
        /// </summary>
        /// <param name="fromStopId">The origin stop ID.</param>
        /// <param name="toStopId">The destination stop ID.</param>
        /// <returns>Pricing details across bus classes.</returns>
        [HttpGet("fare")]
        public async Task<IActionResult> GetFare([FromQuery] int fromStopId, [FromQuery] int toStopId)
        {
            string cacheKey = $"fare:{fromStopId}:{toStopId}";
            if (_cache.TryGetValue(cacheKey, out object? cachedResult))
            {
                return Ok(cachedResult);
            }

            var fares = await _mtcFetcher.GetFareFromRouteAsync(fromStopId, toStopId);

            // Cache ticket prices for 24 hours
            _cache.Set(cacheKey, fares, TimeSpan.FromHours(24));

            return Ok(fares);
        }

        private void ProcessDirection(
            List<Stop> stops, 
            string direction, 
            RouteOption route, 
            string searchStopName, 
            List<ApproachingBus> results)
        {
            var matchedStopIndices = new List<int>();
            for (int i = 0; i < stops.Count; i++)
            {
                if (stops[i].StationName.Contains(searchStopName, StringComparison.OrdinalIgnoreCase))
                {
                    matchedStopIndices.Add(i);
                }
            }

            if (!matchedStopIndices.Any()) return;

            var allVehicles = stops
                .Select(s => s.VehicleDetails)
                .FirstOrDefault(vd => vd != null && vd.Any()) ?? new List<VehicleDetail>();

            var stationToIndex = new Dictionary<int, int>();
            for (int i = 0; i < stops.Count; i++)
            {
                stationToIndex[stops[i].StationId] = i;
            }

            foreach (var stopIdx in matchedStopIndices)
            {
                var targetStop = stops[stopIdx];

                foreach (var vehicle in allVehicles)
                {
                    if (stationToIndex.TryGetValue(vehicle.CurrentLocationId, out int vehicleStopIdx))
                    {
                        if (vehicleStopIdx <= stopIdx)
                        {
                            results.Add(new ApproachingBus
                            {
                                RouteNo = route.RouteNo,
                                RouteName = route.RouteName,
                                Direction = direction,
                                StopName = targetStop.StationName,
                                VehicleNumber = vehicle.VehicleNumber,
                                ServiceType = vehicle.ServiceType,
                                StopsAway = stopIdx - vehicleStopIdx,
                                CurrentStop = stops[vehicleStopIdx].StationName,
                                LastRefresh = vehicle.LastRefreshOn
                            });
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Retrieves the list of all active vehicles on a specific route variation.
        /// Uncached to ensure real-time coordinates and locations.
        /// </summary>
        /// <param name="routeId">The route parent ID.</param>
        /// <returns>A list of active vehicles running on the route.</returns>
        [HttpGet("active-vehicles")]
        public async Task<IActionResult> GetActiveVehicles([FromQuery] int routeId)
        {
            if (routeId <= 0)
            {
                return BadRequest("Invalid route ID.");
            }

            var details = await _mtcFetcher.GetRouteDetailsAsync(routeId);
            if (details == null)
            {
                return NotFound("Route details could not be retrieved.");
            }

            // Create station mappings to resolve the actual vehicle current location ID to stop name
            var upStopsMap = details.Up?.Data?
                .GroupBy(s => s.StationId)
                .ToDictionary(g => g.Key, g => g.First().StationName) ?? new();

            var downStopsMap = details.Down?.Data?
                .GroupBy(s => s.StationId)
                .ToDictionary(g => g.Key, g => g.First().StationName) ?? new();

            var vehicles = new List<ActiveVehicleDto>();

            // Process UP direction
            if (details.Up?.Data != null)
            {
                foreach (var stop in details.Up.Data)
                {
                    if (stop.VehicleDetails == null) continue;
                    foreach (var v in stop.VehicleDetails)
                    {
                        if (vehicles.Any(av => av.VehicleNumber == v.VehicleNumber)) continue;

                        string currentStopName = stop.StationName;
                        int currentStopId = stop.StationId;

                        // Lookup actual current stop name from location ID
                        if (upStopsMap.TryGetValue(v.CurrentLocationId, out var actualName))
                        {
                            currentStopName = actualName;
                            currentStopId = v.CurrentLocationId;
                        }

                        vehicles.Add(new ActiveVehicleDto
                        {
                            VehicleId = v.VehicleId,
                            VehicleNumber = v.VehicleNumber,
                            ServiceType = v.ServiceType,
                            CurrentStopName = currentStopName,
                            CurrentStopId = currentStopId,
                            Direction = "Up",
                            RouteId = routeId
                        });
                    }
                }
            }

            // Process DOWN direction
            if (details.Down?.Data != null)
            {
                foreach (var stop in details.Down.Data)
                {
                    if (stop.VehicleDetails == null) continue;
                    foreach (var v in stop.VehicleDetails)
                    {
                        if (vehicles.Any(av => av.VehicleNumber == v.VehicleNumber)) continue;

                        string currentStopName = stop.StationName;
                        int currentStopId = stop.StationId;

                        if (downStopsMap.TryGetValue(v.CurrentLocationId, out var actualName))
                        {
                            currentStopName = actualName;
                            currentStopId = v.CurrentLocationId;
                        }

                        vehicles.Add(new ActiveVehicleDto
                        {
                            VehicleId = v.VehicleId,
                            VehicleNumber = v.VehicleNumber,
                            ServiceType = v.ServiceType,
                            CurrentStopName = currentStopName,
                            CurrentStopId = currentStopId,
                            Direction = "Down",
                            RouteId = routeId
                        });
                    }
                }
            }

            return Ok(vehicles);
        }

        /// <summary>
        /// Scrapes the public MTC portal for route stop sequence names.
        /// </summary>
        [HttpGet("portal-stops")]
        public async Task<IActionResult> GetPortalStops([FromQuery] string routeNo)
        {
            if (string.IsNullOrWhiteSpace(routeNo))
            {
                return BadRequest("Route number is required.");
            }

            var stops = await _mtcFetcher.GetRouteStopsFromPortalAsync(routeNo);
            return Ok(stops);
        }

        /// <summary>
        /// Scrapes the public MTC portal for all routes passing through a stage.
        /// </summary>
        [HttpGet("portal-stage-routes")]
        public async Task<IActionResult> GetPortalStageRoutes([FromQuery] string stageName)
        {
            if (string.IsNullOrWhiteSpace(stageName))
            {
                return BadRequest("Stage name is required.");
            }

            var routes = await _mtcFetcher.GetRoutesPassingThroughStageAsync(stageName);
            return Ok(routes);
        }
    }
}
