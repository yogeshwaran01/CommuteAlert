using Microsoft.EntityFrameworkCore;
using CommuteAlert.Models;

namespace CommuteAlert
{
    /// <summary>
    /// Database context managing subscription data and notification logs in SQLite.
    /// </summary>
    public class AlertDbContext : DbContext
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="AlertDbContext"/> class.
        /// </summary>
        /// <param name="options">The context options.</param>
        public AlertDbContext(DbContextOptions<AlertDbContext> options) : base(options)
        {
        }

        /// <summary>
        /// Gets or sets the table containing user alert subscriptions.
        /// </summary>
        public DbSet<AlertSubscription> Subscriptions => Set<AlertSubscription>();

        /// <summary>
        /// Gets or sets the table containing notification delivery logs.
        /// </summary>
        public DbSet<NotificationLog> NotificationLogs => Set<NotificationLog>();
    }
}
