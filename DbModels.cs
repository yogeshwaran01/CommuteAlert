using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CommuteAlert.Models
{
    /// <summary>
    /// Represents a user's subscription to get notified when a bus is approaching their stop.
    /// </summary>
    [Table("AlertSubscriptions")]
    public class AlertSubscription
    {
        /// <summary>
        /// Gets or sets the primary key for the subscription.
        /// </summary>
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        /// <summary>
        /// Gets or sets the unique identifier of the user (e.g. session id, email, or device id).
        /// </summary>
        [Required]
        [MaxLength(100)]
        public string UserId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the MTC Route Parent ID.
        /// </summary>
        [Required]
        public int RouteId { get; set; }

        /// <summary>
        /// Gets or sets the route code (e.g. "21G").
        /// </summary>
        [Required]
        [MaxLength(150)]
        public string RouteNo { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the route descriptive name.
        /// </summary>
        [Required]
        [MaxLength(200)]
        public string RouteName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the unique station identifier of the target stop.
        /// </summary>
        [Required]
        public int StopId { get; set; }

        /// <summary>
        /// Gets or sets the name of the target stop.
        /// </summary>
        [Required]
        [MaxLength(200)]
        public string StopName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the direction of travel ("Up" or "Down").
        /// </summary>
        [Required]
        [MaxLength(10)]
        public string Direction { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the threshold of stops away when the user should be alerted (e.g. 3 stops away).
        /// </summary>
        [Required]
        public int StopsAwayThreshold { get; set; }

        /// <summary>
        /// Gets or sets the start time of the commute window (HH:mm format).
        /// </summary>
        [Required]
        [MaxLength(5)]
        public string CommuteWindowStart { get; set; } = "00:00";

        /// <summary>
        /// Gets or sets the end time of the commute window (HH:mm format).
        /// </summary>
        [Required]
        [MaxLength(5)]
        public string CommuteWindowEnd { get; set; } = "23:59";

        /// <summary>
        /// Gets or sets a value indicating whether this subscription is active.
        /// </summary>
        [Required]
        public bool Enabled { get; set; } = true;

        /// <summary>
        /// Gets or sets the browser's Web Push Notification endpoint URL.
        /// </summary>
        [Required]
        public string PushEndpoint { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the user's Web Push cryptographic P256DH key (Base64).
        /// </summary>
        [Required]
        public string PushP256dh { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the user's Web Push cryptographic Authentication Secret (Base64).
        /// </summary>
        [Required]
        public string PushAuth { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the specific vehicle ID to track (null for any bus on the route).
        /// </summary>
        public int? VehicleId { get; set; }

        /// <summary>
        /// Gets or sets the registration number of the specific vehicle to track.
        /// </summary>
        [MaxLength(50)]
        public string? VehicleNumber { get; set; }

        /// <summary>
        /// Gets or sets the trigger type: "Stops" or "Time".
        /// </summary>
        [Required]
        [MaxLength(20)]
        public string TriggerType { get; set; } = "Stops";

        /// <summary>
        /// Gets or sets the threshold in minutes for time-based alerts (null for stops-based).
        /// </summary>
        public int? MinutesThreshold { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether this alert is for a specific bus run and should be deleted after firing.
        /// </summary>
        [Required]
        public bool IsSingleUse { get; set; } = false;
    }

    /// <summary>
    /// Log to track when a notification has been sent for a specific subscription and bus run,
    /// preventing duplicate notifications for the same vehicle trip.
    /// </summary>
    [Table("NotificationLogs")]
    public class NotificationLog
    {
        /// <summary>
        /// Gets or sets the primary key for the log entry.
        /// </summary>
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        /// <summary>
        /// Gets or sets the ID of the subscription this notification was sent for.
        /// </summary>
        [Required]
        public int SubscriptionId { get; set; }

        /// <summary>
        /// Gets or sets the vehicle registration number or identifier.
        /// </summary>
        [Required]
        [MaxLength(50)]
        public string VehicleNumber { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the timestamp when the notification was delivered.
        /// </summary>
        [Required]
        public DateTime NotifiedAt { get; set; } = DateTime.UtcNow;
    }
}
