using System.Net.Http.Json;
using System.Text.Json;
using CommuteAlert.Models;

namespace CommuteAlert
{
    /// <summary>
    /// Contract defining interactions with Chennai MTC's backend services.
    /// </summary>
    public interface IMTCFetcher
    {
        /// <summary>
        /// Searches for matching bus routes by public route number/text (e.g. "21G").
        /// </summary>
        /// <param name="routeText">The search route number or code.</param>
        /// <returns>A list of matching route options.</returns>
        Task<List<RouteOption>> SearchRouteAsync(string routeText);

        /// <summary>
        /// Fetches the stop sequence and live vehicles for a route variation.
        /// </summary>
        /// <param name="routeParentId">The parent identifier of the route.</param>
        /// <returns>The route detail details wrapper, or null on error.</returns>
        Task<RouteDetailsResponse?> GetRouteDetailsAsync(int routeParentId);

        /// <summary>
        /// Searches for bus stops matching a name (acting as autocomplete or nearby locator).
        /// </summary>
        /// <param name="stationName">The name of the station/stop (e.g., "MANDAVELI").</param>
        /// <returns>A list of matched station details.</returns>
        Task<List<NearbyStopOption>> FindNearbyBusStopsAsync(string stationName);

        /// <summary>
        /// Fetches detailed trip progress and telemetry location for a specific active vehicle.
        /// </summary>
        /// <param name="vehicleId">The unique ID of the vehicle.</param>
        /// <returns>The vehicle trip details wrapper, or null on error.</returns>
        Task<VehicleTripResponse?> GetVehicleTripDetailsAsync(int vehicleId);

        /// <summary>
        /// Plans a journey between two stops, identifying transfer connections and transit routes.
        /// </summary>
        /// <param name="fromStationId">The origin station identifier.</param>
        /// <param name="toStationId">The destination station identifier.</param>
        /// <returns>The trip planning result containing routes, or null on error.</returns>
        Task<TripPlannerResponse?> PlanTripAsync(int fromStationId, int toStationId);

        /// <summary>
        /// Fetches the geographic polyline path coordinates of a route for drawing on maps.
        /// </summary>
        /// <param name="routeId">The route parent ID.</param>
        /// <returns>A list of coordinate points along the route.</returns>
        Task<List<RoutePointOption>> GetRoutePointsAsync(int routeId);

        /// <summary>
        /// Computes transit fares between an origin and destination stop.
        /// </summary>
        /// <param name="fromStationId">The origin station identifier.</param>
        /// <param name="toStationId">The destination station identifier.</param>
        /// <returns>A list of fare details across different bus classes.</returns>
        Task<List<FareDetail>> GetFareFromRouteAsync(int fromStationId, int toStationId);

        /// <summary>
        /// Scrapes the public MTC portal to fetch stops sequence for a route code.
        /// </summary>
        /// <param name="routeNo">The route number (e.g. "21G").</param>
        /// <returns>A list of stop names.</returns>
        Task<List<string>> GetRouteStopsFromPortalAsync(string routeNo);

        /// <summary>
        /// Scrapes the public MTC portal to identify all routes passing through a stage.
        /// </summary>
        /// <param name="stageName">The stage name (e.g. "MANDAVELI").</param>
        /// <returns>A list of route numbers.</returns>
        Task<List<string>> GetRoutesPassingThroughStageAsync(string stageName);
    }

    /// <summary>
    /// Service interacting with the MTC Mobile Gateway API.
    /// </summary>
    public class MTCFetcher : IMTCFetcher
    {
        private readonly HttpClient _httpClient;
        private const string BaseUrl = "https://mobilegatewayapi.mtcbusits.in/passangermobileapi/WebAPI";

        /// <summary>
        /// Initializes a new instance of the <see cref="MTCFetcher"/> class.
        /// </summary>
        /// <param name="httpClient">The HTTP Client instance.</param>
        public MTCFetcher(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        /// <summary>
        /// Creates an HttpClientHandler with SSL verification bypassed.
        /// </summary>
        /// <returns>An instance of HttpClientHandler.</returns>
        public static HttpClientHandler GetHttpClientHandler()
        {
            return new HttpClientHandler
            {
                // Bypass SSL verification due to MTC gateway certificate validation issues
                ServerCertificateCustomValidationCallback = (sender, cert, chain, sslPolicyErrors) => true
            };
        }

        /// <inheritdoc />
        public async Task<List<RouteOption>> SearchRouteAsync(string routeText)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/SearchRoute_v2");
            request.Headers.Add("lan", "en");
            request.Headers.Add("deviceType", "WEB");
            
            var payload = new { routetext = routeText };
            request.Content = JsonContent.Create(payload);

            try
            {
                var response = await _httpClient.SendAsync(request);
                response.EnsureSuccessStatusCode();
                
                var result = await response.Content.ReadFromJsonAsync<SearchRouteResponse>();
                return result?.Data ?? new List<RouteOption>();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in SearchRouteAsync: {ex.Message}");
                return new List<RouteOption>();
            }
        }

        /// <inheritdoc />
        public async Task<RouteDetailsResponse?> GetRouteDetailsAsync(int routeParentId)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/SearchByRouteDetails_v4");
            request.Headers.Add("lan", "en");
            request.Headers.Add("deviceType", "WEB");

            var payload = new { routeid = routeParentId, servicetypeid = 0 };
            request.Content = JsonContent.Create(payload);

            try
            {
                var response = await _httpClient.SendAsync(request);
                response.EnsureSuccessStatusCode();

                return await response.Content.ReadFromJsonAsync<RouteDetailsResponse>();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in GetRouteDetailsAsync: {ex.Message}");
                return null;
            }
        }

        /// <inheritdoc />
        public async Task<List<NearbyStopOption>> FindNearbyBusStopsAsync(string stationName)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/FindNearByBusStop_v2");
            request.Headers.Add("lan", "en");
            request.Headers.Add("deviceType", "WEB");

            var payload = new { stationName = stationName };
            request.Content = JsonContent.Create(payload);

            try
            {
                var response = await _httpClient.SendAsync(request);
                response.EnsureSuccessStatusCode();

                var result = await response.Content.ReadFromJsonAsync<NearbyStopsResponse>();
                return result?.Data ?? new List<NearbyStopOption>();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in FindNearbyBusStopsAsync: {ex.Message}");
                return new List<NearbyStopOption>();
            }
        }

        /// <inheritdoc />
        public async Task<VehicleTripResponse?> GetVehicleTripDetailsAsync(int vehicleId)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/VehicleTripDetails_v2");
            request.Headers.Add("lan", "en");
            request.Headers.Add("deviceType", "WEB");

            var payload = new { vehicleId = vehicleId };
            request.Content = JsonContent.Create(payload);

            try
            {
                var response = await _httpClient.SendAsync(request);
                response.EnsureSuccessStatusCode();

                return await response.Content.ReadFromJsonAsync<VehicleTripResponse>();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in GetVehicleTripDetailsAsync: {ex.Message}");
                return null;
            }
        }

        /// <inheritdoc />
        public async Task<TripPlannerResponse?> PlanTripAsync(int fromStationId, int toStationId)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/TripPlannerMSMD");
            request.Headers.Add("lan", "en");
            request.Headers.Add("deviceType", "WEB");

            var payload = new { fromStationId = fromStationId, toStationId = toStationId };
            request.Content = JsonContent.Create(payload);

            try
            {
                var response = await _httpClient.SendAsync(request);
                response.EnsureSuccessStatusCode();

                return await response.Content.ReadFromJsonAsync<TripPlannerResponse>();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in PlanTripAsync: {ex.Message}");
                return null;
            }
        }

        /// <inheritdoc />
        public async Task<List<RoutePointOption>> GetRoutePointsAsync(int routeId)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/RoutePoints");
            request.Headers.Add("lan", "en");
            request.Headers.Add("deviceType", "WEB");

            var payload = new { routeid = routeId };
            request.Content = JsonContent.Create(payload);

            try
            {
                var response = await _httpClient.SendAsync(request);
                response.EnsureSuccessStatusCode();

                var result = await response.Content.ReadFromJsonAsync<RoutePointsResponse>();
                return result?.Data ?? new List<RoutePointOption>();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in GetRoutePointsAsync: {ex.Message}");
                return new List<RoutePointOption>();
            }
        }

        /// <inheritdoc />
        public async Task<List<FareDetail>> GetFareFromRouteAsync(int fromStationId, int toStationId)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/GetFareFromRoute");
            request.Headers.Add("lan", "en");
            request.Headers.Add("deviceType", "WEB");

            var payload = new { fromStationId = fromStationId, toStationId = toStationId };
            request.Content = JsonContent.Create(payload);

            try
            {
                var response = await _httpClient.SendAsync(request);
                response.EnsureSuccessStatusCode();

                var result = await response.Content.ReadFromJsonAsync<FareResponse>();
                return result?.Data ?? new List<FareDetail>();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in GetFareFromRouteAsync: {ex.Message}");
                return new List<FareDetail>();
            }
        }

        /// <inheritdoc />
        public async Task<List<string>> GetRouteStopsFromPortalAsync(string routeNo)
        {
            var stops = new List<string>();
            try
            {
                var html = await _httpClient.GetStringAsync($"https://mtcbus.tn.gov.in/Home/routewiseinfo?selroute={Uri.EscapeDataString(routeNo)}");
                
                int ulStart = html.IndexOf("class=\"route\"");
                if (ulStart == -1) return stops;
                
                int ulEnd = html.IndexOf("</ul>", ulStart);
                if (ulEnd == -1) return stops;

                string ulContent = html.Substring(ulStart, ulEnd - ulStart);

                var matches = System.Text.RegularExpressions.Regex.Matches(ulContent, @"<li><span>\d+<\/span>\s*([^<]+)<\/li>");
                foreach (System.Text.RegularExpressions.Match match in matches)
                {
                    if (match.Groups.Count > 1)
                    {
                        var stopName = match.Groups[1].Value.Trim();
                        stopName = System.Net.WebUtility.HtmlDecode(stopName);
                        stops.Add(stopName);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error scraping stops from portal for route {routeNo}: {ex.Message}");
            }
            return stops;
        }

        /// <inheritdoc />
        public async Task<List<string>> GetRoutesPassingThroughStageAsync(string stageName)
        {
            var routes = new List<string>();
            try
            {
                var getRequest = new HttpRequestMessage(HttpMethod.Get, "https://mtcbus.tn.gov.in/Home/stagewiseinfo");
                var getResponse = await _httpClient.SendAsync(getRequest);
                getResponse.EnsureSuccessStatusCode();

                var html = await getResponse.Content.ReadAsStringAsync();
                
                var csrfMatch = System.Text.RegularExpressions.Regex.Match(html, @"name=""csrf_test_name""\s+value=""([^""]+)""");
                if (!csrfMatch.Success) return routes;
                var csrfToken = csrfMatch.Groups[1].Value;

                string? cookieHeader = null;
                if (getResponse.Headers.TryGetValues("Set-Cookie", out var cookieValues))
                {
                    cookieHeader = string.Join("; ", cookieValues.Select(c => c.Split(';')[0]));
                }

                var postRequest = new HttpRequestMessage(HttpMethod.Post, "https://mtcbus.tn.gov.in/Home/stagewiseinfo");
                if (!string.IsNullOrEmpty(cookieHeader))
                {
                    postRequest.Headers.Add("Cookie", cookieHeader);
                }

                var postData = new List<KeyValuePair<string, string>>
                {
                    new KeyValuePair<string, string>("csrf_test_name", csrfToken),
                    new KeyValuePair<string, string>("swselfrom", stageName),
                    new KeyValuePair<string, string>("submit", "Search")
                };

                postRequest.Content = new FormUrlEncodedContent(postData);

                var postResponse = await _httpClient.SendAsync(postRequest);
                postResponse.EnsureSuccessStatusCode();

                var postHtml = await postResponse.Content.ReadAsStringAsync();

                // Match URLs in the page
                var matches = System.Text.RegularExpressions.Regex.Matches(postHtml, @"href=""[^""]*routewiseinfo\?selroute=([^""&]+)""");
                foreach (System.Text.RegularExpressions.Match match in matches)
                {
                    if (match.Groups.Count > 1)
                    {
                        var route = match.Groups[1].Value.Trim();
                        route = System.Net.WebUtility.UrlDecode(route);
                        if (!routes.Contains(route))
                        {
                            routes.Add(route);
                        }
                    }
                }

                if (!routes.Any())
                {
                    int foundStart = postHtml.IndexOf("Found Routes :");
                    if (foundStart != -1)
                    {
                        var routeMatches = System.Text.RegularExpressions.Regex.Matches(postHtml.Substring(foundStart), @"<li>\s*([^<]+)\s*<\/li>");
                        foreach (System.Text.RegularExpressions.Match match in routeMatches)
                        {
                            var r = match.Groups[1].Value.Trim();
                            if (r.Length > 0 && r.Length < 15 && !routes.Contains(r))
                            {
                                routes.Add(r);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error scraping stage routes for {stageName}: {ex.Message}");
            }
            return routes;
        }
    }
}
