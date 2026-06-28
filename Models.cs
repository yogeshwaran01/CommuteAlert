using System.Text.Json.Serialization;

namespace CommuteAlert.Models
{
    /// <summary>
    /// Represents a basic route option returned when searching for a route by text.
    /// </summary>
    public class RouteOption
    {
        /// <summary>
        /// Gets or sets the unique route ID.
        /// </summary>
        [JsonPropertyName("routeid")]
        public int RouteId { get; set; }

        /// <summary>
        /// Gets or sets the public route number/code (e.g., "21G", "102").
        /// </summary>
        [JsonPropertyName("routeno")]
        public string RouteNo { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the name/description of the route path (e.g., "Broadway to Kelambakkam").
        /// </summary>
        [JsonPropertyName("routename")]
        public string RouteName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the route parent identifier used for querying route details.
        /// </summary>
        [JsonPropertyName("routeparentid")]
        public int RouteParentId { get; set; }

        /// <summary>
        /// Gets or sets the count of active buses currently operating on this route variation.
        /// </summary>
        [JsonPropertyName("active_fleets")]
        public int ActiveFleets { get; set; }
    }

    /// <summary>
    /// Wraps the response structure of the SearchRoute API.
    /// </summary>
    public class SearchRouteResponse
    {
        /// <summary>
        /// Gets or sets the list of matching route options.
        /// </summary>
        [JsonPropertyName("data")]
        public List<RouteOption> Data { get; set; } = new();

        /// <summary>
        /// Gets or sets the status message returned by the server.
        /// </summary>
        [JsonPropertyName("Message")]
        public string Message { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets a value indicating whether the request was successful.
        /// </summary>
        [JsonPropertyName("Issuccess")]
        public bool IsSuccess { get; set; }
    }

    /// <summary>
    /// Represents real-time location and telemetry details for an active vehicle.
    /// </summary>
    public class VehicleDetail
    {
        /// <summary>
        /// Gets or sets the unique vehicle identifier.
        /// </summary>
        [JsonPropertyName("vehicleid")]
        public int VehicleId { get; set; }

        /// <summary>
        /// Gets or sets the registration or fleet number of the vehicle.
        /// </summary>
        [JsonPropertyName("vehiclenumber")]
        public string VehicleNumber { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the type of service (e.g., "Ordinary", "Deluxe", "AC").
        /// </summary>
        [JsonPropertyName("servicetype")]
        public string ServiceType { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the current latitude coordinates of the vehicle.
        /// </summary>
        [JsonPropertyName("centerlat")]
        public double CenterLat { get; set; }

        /// <summary>
        /// Gets or sets the current longitude coordinates of the vehicle.
        /// </summary>
        [JsonPropertyName("centerlong")]
        public double CenterLong { get; set; }

        /// <summary>
        /// Gets or sets the ID of the station/stop where the vehicle was last registered.
        /// </summary>
        [JsonPropertyName("currentlocationid")]
        public int CurrentLocationId { get; set; }

        /// <summary>
        /// Gets or sets the timestamp indicating when the vehicle data was last updated.
        /// </summary>
        [JsonPropertyName("lastrefreshon")]
        public string LastRefreshOn { get; set; } = string.Empty;
    }

    /// <summary>
    /// Represents a transit stop/station as part of a route sequence.
    /// </summary>
    public class Stop
    {
        /// <summary>
        /// Gets or sets the ID of the route this stop belongs to.
        /// </summary>
        [JsonPropertyName("routeid")]
        public int RouteId { get; set; }

        /// <summary>
        /// Gets or sets the unique station identifier.
        /// </summary>
        [JsonPropertyName("stationid")]
        public int StationId { get; set; }

        /// <summary>
        /// Gets or sets the name of the stop/station.
        /// </summary>
        [JsonPropertyName("stationname")]
        public string StationName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the starting terminus of the route.
        /// </summary>
        [JsonPropertyName("from")]
        public string From { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the ending terminus of the route.
        /// </summary>
        [JsonPropertyName("to")]
        public string To { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the route number associated with this stop.
        /// </summary>
        [JsonPropertyName("routeno")]
        public string RouteNo { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the latitude coordinate of the stop center.
        /// </summary>
        [JsonPropertyName("centerlat")]
        public double CenterLat { get; set; }

        /// <summary>
        /// Gets or sets the longitude coordinate of the stop center.
        /// </summary>
        [JsonPropertyName("centerlong")]
        public double CenterLong { get; set; }

        /// <summary>
        /// Gets or sets the list of active vehicles running on the route (available inside stops).
        /// </summary>
        [JsonPropertyName("vehicleDetails")]
        public List<VehicleDetail> VehicleDetails { get; set; } = new();
    }

    /// <summary>
    /// Wraps stop sequence data for a specific direction.
    /// </summary>
    public class RouteDirectionData
    {
        /// <summary>
        /// Gets or sets the list of stops in sequence.
        /// </summary>
        [JsonPropertyName("data")]
        public List<Stop> Data { get; set; } = new();
    }

    /// <summary>
    /// Represents the full detail response of a route including its up and down stops.
    /// </summary>
    public class RouteDetailsResponse
    {
        /// <summary>
        /// Gets or sets the details of the UP direction route.
        /// </summary>
        [JsonPropertyName("up")]
        public RouteDirectionData Up { get; set; } = new();

        /// <summary>
        /// Gets or sets the details of the DOWN direction route.
        /// </summary>
        [JsonPropertyName("down")]
        public RouteDirectionData Down { get; set; } = new();

        /// <summary>
        /// Gets or sets a value indicating whether the details query was successful.
        /// </summary>
        [JsonPropertyName("issuccess")]
        public bool IsSuccess { get; set; }

        /// <summary>
        /// Gets or sets the status message returned by the server.
        /// </summary>
        [JsonPropertyName("message")]
        public string Message { get; set; } = string.Empty;
    }

    /// <summary>
    /// Represents a calculated approaching bus entry relative to a stop.
    /// </summary>
    public class ApproachingBus
    {
        /// <summary>
        /// Gets or sets the public route number/code.
        /// </summary>
        public string RouteNo { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the name/description of the route.
        /// </summary>
        public string RouteName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the direction of travel (Up or Down).
        /// </summary>
        public string Direction { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the target stop name where the bus will arrive.
        /// </summary>
        public string StopName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the registration/fleet number of the approaching vehicle.
        /// </summary>
        public string VehicleNumber { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the service type of the vehicle.
        /// </summary>
        public string ServiceType { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the number of stops remaining before reaching the target stop.
        /// </summary>
        public int StopsAway { get; set; }

        /// <summary>
        /// Gets or sets the stop where the vehicle is currently situated.
        /// </summary>
        public string CurrentStop { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the last updated timestamp of the bus telemetry.
        /// </summary>
        public string LastRefresh { get; set; } = string.Empty;
    }

    /// <summary>
    /// Represents a stop search result returned by the nearby stop/autocomplete search API.
    /// </summary>
    public class NearbyStopOption
    {
        [JsonPropertyName("srno")]
        public int SrNo { get; set; }

        [JsonPropertyName("routeno")]
        public string RouteNo { get; set; } = string.Empty;

        [JsonPropertyName("routeid")]
        public int RouteId { get; set; }

        [JsonPropertyName("center_lat")]
        public double CenterLat { get; set; }

        [JsonPropertyName("center_lon")]
        public double CenterLon { get; set; }

        [JsonPropertyName("routename")]
        public string RouteName { get; set; } = string.Empty;

        [JsonPropertyName("geofencetypeid")]
        public int GeofenceTypeId { get; set; }
    }

    /// <summary>
    /// Wraps the response structure of the nearby stop/autocomplete search API.
    /// </summary>
    public class NearbyStopsResponse
    {
        [JsonPropertyName("data")]
        public List<NearbyStopOption> Data { get; set; } = new();

        [JsonPropertyName("Message")]
        public string Message { get; set; } = string.Empty;

        [JsonPropertyName("Issuccess")]
        public bool IsSuccess { get; set; }
    }

    /// <summary>
    /// Represents the scheduled stop-by-stop details in a vehicle's current trip.
    /// </summary>
    public class VehicleRouteDetail
    {
        [JsonPropertyName("tripid")]
        public long TripId { get; set; }

        [JsonPropertyName("routeno")]
        public string RouteNo { get; set; } = string.Empty;

        [JsonPropertyName("routename")]
        public string RouteName { get; set; } = string.Empty;

        [JsonPropertyName("vehicleregno")]
        public string VehicleRegNo { get; set; } = string.Empty;

        [JsonPropertyName("busno")]
        public string BusNo { get; set; } = string.Empty;

        [JsonPropertyName("tripstatus")]
        public string TripStatus { get; set; } = string.Empty;

        [JsonPropertyName("sourcestation")]
        public string SourceStation { get; set; } = string.Empty;

        [JsonPropertyName("destinationstation")]
        public string DestinationStation { get; set; } = string.Empty;

        [JsonPropertyName("servicetype")]
        public string ServiceType { get; set; } = string.Empty;

        [JsonPropertyName("lastupdatedat")]
        public string LastUpdatedAt { get; set; } = string.Empty;

        [JsonPropertyName("stationname")]
        public string StationName { get; set; } = string.Empty;

        [JsonPropertyName("stationid")]
        public int StationId { get; set; }

        [JsonPropertyName("actual_arrivaltime")]
        public string ActualArrivalTime { get; set; } = string.Empty;

        [JsonPropertyName("eta")]
        public string Eta { get; set; } = string.Empty;

        [JsonPropertyName("latitude")]
        public double Latitude { get; set; }

        [JsonPropertyName("longitude")]
        public double Longitude { get; set; }

        [JsonPropertyName("currentstop")]
        public string CurrentStop { get; set; } = string.Empty;

        [JsonPropertyName("nextstop")]
        public string NextStop { get; set; } = string.Empty;

        [JsonPropertyName("laststop")]
        public string LastStop { get; set; } = string.Empty;

        [JsonPropertyName("currlatitude")]
        public double CurrLatitude { get; set; }

        [JsonPropertyName("currlongitude")]
        public double CurrLongitude { get; set; }
    }

    /// <summary>
    /// Represents the active telemetry location record of a vehicle.
    /// </summary>
    public class VehicleLiveLocation
    {
        [JsonPropertyName("latitude")]
        public double Latitude { get; set; }

        [JsonPropertyName("longitude")]
        public double Longitude { get; set; }

        [JsonPropertyName("location")]
        public string Location { get; set; } = string.Empty;

        [JsonPropertyName("nextstop")]
        public string NextStop { get; set; } = string.Empty;

        [JsonPropertyName("previousstop")]
        public string PreviousStop { get; set; } = string.Empty;

        [JsonPropertyName("vehicleid")]
        public int VehicleId { get; set; }

        [JsonPropertyName("vehiclenumber")]
        public string VehicleNumber { get; set; } = string.Empty;

        [JsonPropertyName("lastrefreshon")]
        public string LastRefreshOn { get; set; } = string.Empty;
    }

    /// <summary>
    /// Wraps the response structure of the vehicle trip details API.
    /// </summary>
    public class VehicleTripResponse
    {
        [JsonPropertyName("RouteDetails")]
        public List<VehicleRouteDetail> RouteDetails { get; set; } = new();

        [JsonPropertyName("LiveLocation")]
        public List<VehicleLiveLocation> LiveLocation { get; set; } = new();

        [JsonPropertyName("Message")]
        public string Message { get; set; } = string.Empty;

        [JsonPropertyName("Issuccess")]
        public bool IsSuccess { get; set; }
    }

    /// <summary>
    /// Represents an individual coordinate point on a route path.
    /// </summary>
    public class RoutePointOption
    {
        [JsonPropertyName("latitude")]
        public string Latitude { get; set; } = string.Empty;

        [JsonPropertyName("longitude")]
        public string Longitude { get; set; } = string.Empty;
    }

    /// <summary>
    /// Wraps the response structure of the route coordinate points API.
    /// </summary>
    public class RoutePointsResponse
    {
        [JsonPropertyName("data")]
        public List<RoutePointOption> Data { get; set; } = new();

        [JsonPropertyName("Message")]
        public string Message { get; set; } = string.Empty;

        [JsonPropertyName("Issuccess")]
        public bool IsSuccess { get; set; }
    }

    /// <summary>
    /// Wraps the response structure of the transit trip planner.
    /// </summary>
    public class TripPlannerResponse
    {
        [JsonPropertyName("data")]
        public TripPlannerData Data { get; set; } = new();

        [JsonPropertyName("Message")]
        public string Message { get; set; } = string.Empty;

        [JsonPropertyName("Issuccess")]
        public bool IsSuccess { get; set; }
    }

    /// <summary>
    /// Holds list of direct and transfer routes for journey planning.
    /// </summary>
    public class TripPlannerData
    {
        [JsonPropertyName("directRoutes")]
        public List<object> DirectRoutes { get; set; } = new();

        [JsonPropertyName("transferRoutes")]
        public List<object> TransferRoutes { get; set; } = new();
    }

    /// <summary>
    /// Represents individual stop fare information.
    /// </summary>
    public class FareDetail
    {
        [JsonPropertyName("routeid")]
        public int RouteId { get; set; }

        [JsonPropertyName("fare")]
        public double Fare { get; set; }

        [JsonPropertyName("servicetype")]
        public string ServiceType { get; set; } = string.Empty;
    }

    /// <summary>
    /// Wraps the response structure of the fare calculation query.
    /// </summary>
    public class FareResponse
    {
        [JsonPropertyName("data")]
        public List<FareDetail> Data { get; set; } = new();

        [JsonPropertyName("Message")]
        public string Message { get; set; } = string.Empty;

        [JsonPropertyName("Issuccess")]
        public bool IsSuccess { get; set; }
    }

    /// <summary>
    /// Represents an active vehicle's status DTO for UI visualization.
    /// </summary>
    public class ActiveVehicleDto
    {
        public int VehicleId { get; set; }
        public string VehicleNumber { get; set; } = string.Empty;
        public string ServiceType { get; set; } = string.Empty;
        public string CurrentStopName { get; set; } = string.Empty;
        public int CurrentStopId { get; set; }
        public string Direction { get; set; } = string.Empty; // "Up" or "Down"
        public int RouteId { get; set; }
    }
}
