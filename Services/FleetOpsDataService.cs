using FleetOps.Models;
using Microsoft.Data.Sqlite;

namespace FleetOps.Services;

public sealed class FleetOpsDataService
{
    private readonly string _connectionString;

    public FleetOpsDataService()
    {
        DatabasePath = Path.Combine(AppContext.BaseDirectory, "FleetOps.db");
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate
        }.ToString();
    }

    public string DatabasePath { get; }

    public async Task InitializeAsync()
    {
        await using var connection = await OpenConnectionAsync();
        var command = connection.CreateCommand();
        command.CommandText =
            """
            CREATE TABLE IF NOT EXISTS Customers (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL,
                Phone TEXT,
                Email TEXT,
                Organization TEXT,
                Notes TEXT
            );

            CREATE TABLE IF NOT EXISTS Quotes (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                CustomerId INTEGER NOT NULL,
                Hours REAL NOT NULL,
                Miles REAL NOT NULL,
                VehicleType TEXT NOT NULL,
                BaseRate REAL NOT NULL,
                PerHourRate REAL NOT NULL,
                PerMileRate REAL NOT NULL,
                FuelSurchargePercent REAL NOT NULL,
                GratuityPercent REAL NOT NULL,
                ExtraFees REAL NOT NULL,
                TaxRate REAL NOT NULL,
                SubTotal REAL NOT NULL,
                Total REAL NOT NULL,
                Status TEXT NOT NULL,
                CreatedAt TEXT NOT NULL,
                Notes TEXT,
                FOREIGN KEY (CustomerId) REFERENCES Customers(Id) ON DELETE CASCADE
            );

            CREATE TABLE IF NOT EXISTS Bookings (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                QuoteId INTEGER NULL,
                CustomerId INTEGER NOT NULL,
                TripId INTEGER NULL,
                CreatedAt TEXT NOT NULL,
                StartTime TEXT NOT NULL,
                EndTime TEXT NOT NULL,
                Amount REAL NOT NULL,
                DepositAmount REAL NOT NULL,
                BalanceAmount REAL NOT NULL,
                Status TEXT NOT NULL,
                Notes TEXT,
                FOREIGN KEY (QuoteId) REFERENCES Quotes(Id) ON DELETE SET NULL,
                FOREIGN KEY (CustomerId) REFERENCES Customers(Id) ON DELETE CASCADE
            );

            CREATE TABLE IF NOT EXISTS Drivers (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL,
                Phone TEXT,
                Email TEXT,
                Status TEXT NOT NULL,
                Notes TEXT
            );

            CREATE TABLE IF NOT EXISTS Vehicles (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL,
                Type TEXT NOT NULL,
                Capacity INTEGER NOT NULL,
                Status TEXT NOT NULL,
                Notes TEXT
            );

            CREATE TABLE IF NOT EXISTS Trips (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                BookingId INTEGER NULL,
                CustomerId INTEGER NOT NULL,
                Title TEXT NOT NULL,
                StartTime TEXT NOT NULL,
                EndTime TEXT NOT NULL,
                Status TEXT NOT NULL,
                DriverId INTEGER NULL,
                VehicleId INTEGER NULL,
                Origin TEXT,
                Destination TEXT,
                Notes TEXT,
                FOREIGN KEY (BookingId) REFERENCES Bookings(Id) ON DELETE SET NULL,
                FOREIGN KEY (CustomerId) REFERENCES Customers(Id) ON DELETE CASCADE,
                FOREIGN KEY (DriverId) REFERENCES Drivers(Id) ON DELETE SET NULL,
                FOREIGN KEY (VehicleId) REFERENCES Vehicles(Id) ON DELETE SET NULL
            );

            CREATE TABLE IF NOT EXISTS TripStops (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                TripId INTEGER NOT NULL,
                StopOrder INTEGER NOT NULL,
                Location TEXT NOT NULL,
                Notes TEXT,
                FOREIGN KEY (TripId) REFERENCES Trips(Id) ON DELETE CASCADE
            );

            CREATE TABLE IF NOT EXISTS Invoices (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                BookingId INTEGER NOT NULL,
                InvoiceNumber TEXT NOT NULL,
                TotalAmount REAL NOT NULL,
                DepositAmount REAL NOT NULL,
                AmountPaid REAL NOT NULL,
                BalanceAmount REAL NOT NULL,
                Status TEXT NOT NULL,
                IssuedAt TEXT NOT NULL,
                DueAt TEXT NOT NULL,
                Notes TEXT,
                FOREIGN KEY (BookingId) REFERENCES Bookings(Id) ON DELETE CASCADE
            );

            CREATE TABLE IF NOT EXISTS Payments (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                InvoiceId INTEGER NOT NULL,
                Amount REAL NOT NULL,
                PaidAt TEXT NOT NULL,
                Method TEXT NOT NULL,
                Notes TEXT,
                FOREIGN KEY (InvoiceId) REFERENCES Invoices(Id) ON DELETE CASCADE
            );

            CREATE TABLE IF NOT EXISTS Settings (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Key TEXT NOT NULL UNIQUE,
                Value TEXT NOT NULL,
                UpdatedAt TEXT NOT NULL
            );
            """;
        await command.ExecuteNonQueryAsync();

        await EnsureSeedDataAsync(connection);
    }

    public async Task<DashboardSnapshot> GetDashboardAsync()
    {
        await using var connection = await OpenConnectionAsync();
        var snapshot = new DashboardSnapshot();

        var totalsCommand = connection.CreateCommand();
        totalsCommand.CommandText =
            """
            SELECT
                IFNULL((SELECT SUM(TotalAmount) FROM Invoices), 0),
                IFNULL((SELECT COUNT(*) FROM Trips WHERE datetime(StartTime) >= datetime('now') AND Status <> 'Completed'), 0),
                IFNULL((SELECT COUNT(*) FROM Bookings WHERE Status IN ('Pending', 'Confirmed')), 0);
            """;

        await using (var reader = await totalsCommand.ExecuteReaderAsync())
        {
            if (await reader.ReadAsync())
            {
                snapshot.TotalRevenue = GetDecimal(reader, 0);
                snapshot.UpcomingTrips = GetInt(reader, 1);
                snapshot.ActiveBookings = GetInt(reader, 2);
            }
        }

        var revenueCommand = connection.CreateCommand();
        revenueCommand.CommandText =
            """
            SELECT strftime('%Y-%m', IssuedAt) AS RevenueMonth, SUM(TotalAmount) AS Revenue
            FROM Invoices
            GROUP BY RevenueMonth
            ORDER BY RevenueMonth DESC
            LIMIT 6;
            """;

        var revenuePoints = new List<MonthlyRevenuePoint>();
        await using (var reader = await revenueCommand.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                var monthText = reader.IsDBNull(0) ? DateTime.Now.ToString("yyyy-MM") : reader.GetString(0);
                var month = DateTime.TryParse($"{monthText}-01", out var parsed) ? parsed : DateTime.Now;
                revenuePoints.Add(new MonthlyRevenuePoint
                {
                    Label = month.ToString("MMM yy"),
                    Revenue = GetDecimal(reader, 1)
                });
            }
        }

        revenuePoints.Reverse();
        var maxRevenue = revenuePoints.Count == 0 ? 1m : revenuePoints.Max(x => x.Revenue);
        foreach (var point in revenuePoints)
        {
            point.Height = maxRevenue == 0m ? 16d : Math.Max(16d, (double)(point.Revenue / maxRevenue) * 140d);
        }

        snapshot.RevenueByMonth = revenuePoints;

        var upcomingTripsCommand = connection.CreateCommand();
        upcomingTripsCommand.CommandText =
            """
            SELECT t.Id, t.BookingId, t.CustomerId, c.Name, t.Title, t.StartTime, t.EndTime, t.Status,
                   t.DriverId, IFNULL(d.Name, ''), t.VehicleId, IFNULL(v.Name, ''), IFNULL(t.Origin, ''),
                   IFNULL(t.Destination, ''), IFNULL(t.Notes, '')
            FROM Trips t
            INNER JOIN Customers c ON c.Id = t.CustomerId
            LEFT JOIN Drivers d ON d.Id = t.DriverId
            LEFT JOIN Vehicles v ON v.Id = t.VehicleId
            WHERE datetime(t.StartTime) >= datetime('now')
            ORDER BY datetime(t.StartTime)
            LIMIT 5;
            """;
        snapshot.UpcomingTripItems = await ReadTripsAsync(upcomingTripsCommand);

        var bookingsCommand = connection.CreateCommand();
        bookingsCommand.CommandText =
            """
            SELECT b.Id, b.QuoteId, b.CustomerId, c.Name, b.TripId, b.CreatedAt, b.StartTime, b.EndTime,
                   b.Amount, b.DepositAmount, b.BalanceAmount, b.Status, IFNULL(b.Notes, '')
            FROM Bookings b
            INNER JOIN Customers c ON c.Id = b.CustomerId
            WHERE b.Status IN ('Pending', 'Confirmed')
            ORDER BY datetime(b.StartTime)
            LIMIT 5;
            """;
        snapshot.ActiveBookingItems = await ReadBookingsAsync(bookingsCommand);

        return snapshot;
    }

    public async Task<List<Customer>> GetCustomersAsync()
    {
        await using var connection = await OpenConnectionAsync();
        var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Name, IFNULL(Phone, ''), IFNULL(Email, ''), IFNULL(Organization, ''), IFNULL(Notes, '') FROM Customers ORDER BY Name;";

        var customers = new List<Customer>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            customers.Add(new Customer
            {
                Id = GetInt(reader, 0),
                Name = GetString(reader, 1),
                Phone = GetString(reader, 2),
                Email = GetString(reader, 3),
                Organization = GetString(reader, 4),
                Notes = GetString(reader, 5)
            });
        }

        return customers;
    }

    public async Task SaveCustomerAsync(Customer customer)
    {
        await using var connection = await OpenConnectionAsync();
        var command = connection.CreateCommand();

        if (customer.Id == 0)
        {
            command.CommandText =
                """
                INSERT INTO Customers (Name, Phone, Email, Organization, Notes)
                VALUES (@Name, @Phone, @Email, @Organization, @Notes);
                SELECT last_insert_rowid();
                """;
        }
        else
        {
            command.CommandText =
                """
                UPDATE Customers
                SET Name = @Name,
                    Phone = @Phone,
                    Email = @Email,
                    Organization = @Organization,
                    Notes = @Notes
                WHERE Id = @Id;
                SELECT @Id;
                """;
            command.Parameters.AddWithValue("@Id", customer.Id);
        }

        command.Parameters.AddWithValue("@Name", customer.Name);
        command.Parameters.AddWithValue("@Phone", customer.Phone);
        command.Parameters.AddWithValue("@Email", customer.Email);
        command.Parameters.AddWithValue("@Organization", customer.Organization);
        command.Parameters.AddWithValue("@Notes", customer.Notes);

        customer.Id = Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    public async Task DeleteCustomerAsync(int customerId)
    {
        await using var connection = await OpenConnectionAsync();
        var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Customers WHERE Id = @Id;";
        command.Parameters.AddWithValue("@Id", customerId);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<List<Quote>> GetQuotesAsync()
    {
        await using var connection = await OpenConnectionAsync();
        var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT q.Id, q.CustomerId, c.Name, q.Hours, q.Miles, q.VehicleType, q.BaseRate, q.PerHourRate,
                   q.PerMileRate, q.FuelSurchargePercent, q.GratuityPercent, q.ExtraFees, q.TaxRate,
                   q.SubTotal, q.Total, q.Status, q.CreatedAt, IFNULL(q.Notes, '')
            FROM Quotes q
            INNER JOIN Customers c ON c.Id = q.CustomerId
            ORDER BY datetime(q.CreatedAt) DESC;
            """;

        var quotes = new List<Quote>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var quote = new Quote
            {
                Id = GetInt(reader, 0),
                CustomerId = GetInt(reader, 1),
                CustomerName = GetString(reader, 2),
                Hours = GetDecimal(reader, 3),
                Miles = GetDecimal(reader, 4),
                VehicleType = GetString(reader, 5),
                BaseRate = GetDecimal(reader, 6),
                PerHourRate = GetDecimal(reader, 7),
                PerMileRate = GetDecimal(reader, 8),
                FuelSurchargePercent = GetDecimal(reader, 9),
                GratuityPercent = GetDecimal(reader, 10),
                ExtraFees = GetDecimal(reader, 11),
                TaxRate = GetDecimal(reader, 12),
                Status = GetString(reader, 15),
                CreatedAt = GetDateTime(reader, 16),
                Notes = GetString(reader, 17)
            };
            quote.Recalculate();
            quotes.Add(quote);
        }

        return quotes;
    }

    public async Task SaveQuoteAsync(Quote quote)
    {
        quote.Recalculate();

        await using var connection = await OpenConnectionAsync();
        var command = connection.CreateCommand();
        if (quote.Id == 0)
        {
            command.CommandText =
                """
                INSERT INTO Quotes
                    (CustomerId, Hours, Miles, VehicleType, BaseRate, PerHourRate, PerMileRate, FuelSurchargePercent,
                     GratuityPercent, ExtraFees, TaxRate, SubTotal, Total, Status, CreatedAt, Notes)
                VALUES
                    (@CustomerId, @Hours, @Miles, @VehicleType, @BaseRate, @PerHourRate, @PerMileRate, @FuelSurchargePercent,
                     @GratuityPercent, @ExtraFees, @TaxRate, @SubTotal, @Total, @Status, @CreatedAt, @Notes);
                SELECT last_insert_rowid();
                """;
        }
        else
        {
            command.CommandText =
                """
                UPDATE Quotes
                SET CustomerId = @CustomerId,
                    Hours = @Hours,
                    Miles = @Miles,
                    VehicleType = @VehicleType,
                    BaseRate = @BaseRate,
                    PerHourRate = @PerHourRate,
                    PerMileRate = @PerMileRate,
                    FuelSurchargePercent = @FuelSurchargePercent,
                    GratuityPercent = @GratuityPercent,
                    ExtraFees = @ExtraFees,
                    TaxRate = @TaxRate,
                    SubTotal = @SubTotal,
                    Total = @Total,
                    Status = @Status,
                    Notes = @Notes
                WHERE Id = @Id;
                SELECT @Id;
                """;
            command.Parameters.AddWithValue("@Id", quote.Id);
        }

        command.Parameters.AddWithValue("@CustomerId", quote.CustomerId);
        command.Parameters.AddWithValue("@Hours", quote.Hours);
        command.Parameters.AddWithValue("@Miles", quote.Miles);
        command.Parameters.AddWithValue("@VehicleType", quote.VehicleType);
        command.Parameters.AddWithValue("@BaseRate", quote.BaseRate);
        command.Parameters.AddWithValue("@PerHourRate", quote.PerHourRate);
        command.Parameters.AddWithValue("@PerMileRate", quote.PerMileRate);
        command.Parameters.AddWithValue("@FuelSurchargePercent", quote.FuelSurchargePercent);
        command.Parameters.AddWithValue("@GratuityPercent", quote.GratuityPercent);
        command.Parameters.AddWithValue("@ExtraFees", quote.ExtraFees);
        command.Parameters.AddWithValue("@TaxRate", quote.TaxRate);
        command.Parameters.AddWithValue("@SubTotal", quote.SubTotal);
        command.Parameters.AddWithValue("@Total", quote.Total);
        command.Parameters.AddWithValue("@Status", quote.Status);
        command.Parameters.AddWithValue("@CreatedAt", ToIso(quote.CreatedAt));
        command.Parameters.AddWithValue("@Notes", quote.Notes);
        quote.Id = Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    public async Task DeleteQuoteAsync(int quoteId)
    {
        await using var connection = await OpenConnectionAsync();
        var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Quotes WHERE Id = @Id;";
        command.Parameters.AddWithValue("@Id", quoteId);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<int> ConvertQuoteToBookingAsync(int quoteId)
    {
        await using var connection = await OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        var quoteLookup = connection.CreateCommand();
        quoteLookup.Transaction = transaction;
        quoteLookup.CommandText =
            """
            SELECT q.Id, q.CustomerId, c.Name, q.VehicleType, q.Total, q.Hours, IFNULL(q.Notes, '')
            FROM Quotes q
            INNER JOIN Customers c ON c.Id = q.CustomerId
            WHERE q.Id = @QuoteId;
            """;
        quoteLookup.Parameters.AddWithValue("@QuoteId", quoteId);

        int customerId;
        string customerName;
        string vehicleType;
        decimal total;
        decimal hours;
        string notes;

        await using (var reader = await quoteLookup.ExecuteReaderAsync())
        {
            if (!await reader.ReadAsync())
            {
                return 0;
            }

            customerId = GetInt(reader, 1);
            customerName = GetString(reader, 2);
            vehicleType = GetString(reader, 3);
            total = GetDecimal(reader, 4);
            hours = GetDecimal(reader, 5);
            notes = GetString(reader, 6);
        }

        var start = DateTime.Today.AddDays(2).AddHours(9);
        var end = start.AddHours((double)Math.Max(1m, hours));

        var bookingCommand = connection.CreateCommand();
        bookingCommand.Transaction = transaction;
        bookingCommand.CommandText =
            """
            INSERT INTO Bookings
                (QuoteId, CustomerId, TripId, CreatedAt, StartTime, EndTime, Amount, DepositAmount, BalanceAmount, Status, Notes)
            VALUES
                (@QuoteId, @CustomerId, NULL, @CreatedAt, @StartTime, @EndTime, @Amount, @DepositAmount, @BalanceAmount, @Status, @Notes);
            SELECT last_insert_rowid();
            """;
        bookingCommand.Parameters.AddWithValue("@QuoteId", quoteId);
        bookingCommand.Parameters.AddWithValue("@CustomerId", customerId);
        bookingCommand.Parameters.AddWithValue("@CreatedAt", ToIso(DateTime.Now));
        bookingCommand.Parameters.AddWithValue("@StartTime", ToIso(start));
        bookingCommand.Parameters.AddWithValue("@EndTime", ToIso(end));
        bookingCommand.Parameters.AddWithValue("@Amount", total);
        bookingCommand.Parameters.AddWithValue("@DepositAmount", 0m);
        bookingCommand.Parameters.AddWithValue("@BalanceAmount", total);
        bookingCommand.Parameters.AddWithValue("@Status", "Confirmed");
        bookingCommand.Parameters.AddWithValue("@Notes", notes);
        var bookingId = Convert.ToInt32(await bookingCommand.ExecuteScalarAsync());

        var tripCommand = connection.CreateCommand();
        tripCommand.Transaction = transaction;
        tripCommand.CommandText =
            """
            INSERT INTO Trips
                (BookingId, CustomerId, Title, StartTime, EndTime, Status, DriverId, VehicleId, Origin, Destination, Notes)
            VALUES
                (@BookingId, @CustomerId, @Title, @StartTime, @EndTime, 'Pending', NULL, NULL, '', '', @Notes);
            SELECT last_insert_rowid();
            """;
        tripCommand.Parameters.AddWithValue("@BookingId", bookingId);
        tripCommand.Parameters.AddWithValue("@CustomerId", customerId);
        tripCommand.Parameters.AddWithValue("@Title", $"{customerName} - {vehicleType}");
        tripCommand.Parameters.AddWithValue("@StartTime", ToIso(start));
        tripCommand.Parameters.AddWithValue("@EndTime", ToIso(end));
        tripCommand.Parameters.AddWithValue("@Notes", $"Generated from quote #{quoteId}. {notes}".Trim());
        var tripId = Convert.ToInt32(await tripCommand.ExecuteScalarAsync());

        var updateBooking = connection.CreateCommand();
        updateBooking.Transaction = transaction;
        updateBooking.CommandText = "UPDATE Bookings SET TripId = @TripId WHERE Id = @BookingId;";
        updateBooking.Parameters.AddWithValue("@TripId", tripId);
        updateBooking.Parameters.AddWithValue("@BookingId", bookingId);
        await updateBooking.ExecuteNonQueryAsync();

        var updateQuote = connection.CreateCommand();
        updateQuote.Transaction = transaction;
        updateQuote.CommandText = "UPDATE Quotes SET Status = 'Converted' WHERE Id = @QuoteId;";
        updateQuote.Parameters.AddWithValue("@QuoteId", quoteId);
        await updateQuote.ExecuteNonQueryAsync();

        await transaction.CommitAsync();
        return bookingId;
    }

    public async Task<List<Quote>> GetCustomerQuoteHistoryAsync(int customerId)
    {
        await using var connection = await OpenConnectionAsync();
        var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT q.Id, q.CustomerId, c.Name, q.Hours, q.Miles, q.VehicleType, q.BaseRate, q.PerHourRate,
                   q.PerMileRate, q.FuelSurchargePercent, q.GratuityPercent, q.ExtraFees, q.TaxRate,
                   q.SubTotal, q.Total, q.Status, q.CreatedAt, IFNULL(q.Notes, '')
            FROM Quotes q
            INNER JOIN Customers c ON c.Id = q.CustomerId
            WHERE q.CustomerId = @CustomerId
            ORDER BY datetime(q.CreatedAt) DESC;
            """;
        command.Parameters.AddWithValue("@CustomerId", customerId);

        var items = new List<Quote>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var quote = new Quote
            {
                Id = GetInt(reader, 0),
                CustomerId = GetInt(reader, 1),
                CustomerName = GetString(reader, 2),
                Hours = GetDecimal(reader, 3),
                Miles = GetDecimal(reader, 4),
                VehicleType = GetString(reader, 5),
                BaseRate = GetDecimal(reader, 6),
                PerHourRate = GetDecimal(reader, 7),
                PerMileRate = GetDecimal(reader, 8),
                FuelSurchargePercent = GetDecimal(reader, 9),
                GratuityPercent = GetDecimal(reader, 10),
                ExtraFees = GetDecimal(reader, 11),
                TaxRate = GetDecimal(reader, 12),
                Status = GetString(reader, 15),
                CreatedAt = GetDateTime(reader, 16),
                Notes = GetString(reader, 17)
            };
            quote.Recalculate();
            items.Add(quote);
        }

        return items;
    }

    public async Task<List<Booking>> GetCustomerBookingHistoryAsync(int customerId)
    {
        await using var connection = await OpenConnectionAsync();
        var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT b.Id, b.QuoteId, b.CustomerId, c.Name, b.TripId, b.CreatedAt, b.StartTime, b.EndTime,
                   b.Amount, b.DepositAmount, b.BalanceAmount, b.Status, IFNULL(b.Notes, '')
            FROM Bookings b
            INNER JOIN Customers c ON c.Id = b.CustomerId
            WHERE b.CustomerId = @CustomerId
            ORDER BY datetime(b.StartTime) DESC;
            """;
        command.Parameters.AddWithValue("@CustomerId", customerId);
        return await ReadBookingsAsync(command);
    }

    public async Task<List<Booking>> GetBookingsAsync()
    {
        await using var connection = await OpenConnectionAsync();
        var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT b.Id, b.QuoteId, b.CustomerId, c.Name, b.TripId, b.CreatedAt, b.StartTime, b.EndTime,
                   b.Amount, b.DepositAmount, b.BalanceAmount, b.Status, IFNULL(b.Notes, '')
            FROM Bookings b
            INNER JOIN Customers c ON c.Id = b.CustomerId
            ORDER BY datetime(b.StartTime) DESC;
            """;
        return await ReadBookingsAsync(command);
    }

    public async Task<List<Trip>> GetTripsAsync()
    {
        await using var connection = await OpenConnectionAsync();
        var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT t.Id, t.BookingId, t.CustomerId, c.Name, t.Title, t.StartTime, t.EndTime, t.Status,
                   t.DriverId, IFNULL(d.Name, ''), t.VehicleId, IFNULL(v.Name, ''), IFNULL(t.Origin, ''),
                   IFNULL(t.Destination, ''), IFNULL(t.Notes, '')
            FROM Trips t
            INNER JOIN Customers c ON c.Id = t.CustomerId
            LEFT JOIN Drivers d ON d.Id = t.DriverId
            LEFT JOIN Vehicles v ON v.Id = t.VehicleId
            ORDER BY datetime(t.StartTime);
            """;

        return await ReadTripsAsync(command);
    }

    public async Task<List<TripStop>> GetTripStopsAsync(int tripId)
    {
        await using var connection = await OpenConnectionAsync();
        var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT Id, TripId, StopOrder, Location, IFNULL(Notes, '')
            FROM TripStops
            WHERE TripId = @TripId
            ORDER BY StopOrder;
            """;
        command.Parameters.AddWithValue("@TripId", tripId);

        var stops = new List<TripStop>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            stops.Add(new TripStop
            {
                Id = GetInt(reader, 0),
                TripId = GetInt(reader, 1),
                StopOrder = GetInt(reader, 2),
                Location = GetString(reader, 3),
                Notes = GetString(reader, 4)
            });
        }

        return stops;
    }

    public async Task SaveTripAsync(Trip trip, IEnumerable<TripStop> stops)
    {
        await using var connection = await OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        var command = connection.CreateCommand();
        command.Transaction = transaction;
        if (trip.Id == 0)
        {
            command.CommandText =
                """
                INSERT INTO Trips
                    (BookingId, CustomerId, Title, StartTime, EndTime, Status, DriverId, VehicleId, Origin, Destination, Notes)
                VALUES
                    (@BookingId, @CustomerId, @Title, @StartTime, @EndTime, @Status, @DriverId, @VehicleId, @Origin, @Destination, @Notes);
                SELECT last_insert_rowid();
                """;
        }
        else
        {
            command.CommandText =
                """
                UPDATE Trips
                SET BookingId = @BookingId,
                    CustomerId = @CustomerId,
                    Title = @Title,
                    StartTime = @StartTime,
                    EndTime = @EndTime,
                    Status = @Status,
                    DriverId = @DriverId,
                    VehicleId = @VehicleId,
                    Origin = @Origin,
                    Destination = @Destination,
                    Notes = @Notes
                WHERE Id = @Id;
                SELECT @Id;
                """;
            command.Parameters.AddWithValue("@Id", trip.Id);
        }

        command.Parameters.AddWithValue("@BookingId", trip.BookingId is null ? DBNull.Value : trip.BookingId.Value);
        command.Parameters.AddWithValue("@CustomerId", trip.CustomerId);
        command.Parameters.AddWithValue("@Title", trip.Title);
        command.Parameters.AddWithValue("@StartTime", ToIso(trip.StartTime));
        command.Parameters.AddWithValue("@EndTime", ToIso(trip.EndTime));
        command.Parameters.AddWithValue("@Status", trip.Status);
        command.Parameters.AddWithValue("@DriverId", trip.DriverId is null ? DBNull.Value : trip.DriverId.Value);
        command.Parameters.AddWithValue("@VehicleId", trip.VehicleId is null ? DBNull.Value : trip.VehicleId.Value);
        command.Parameters.AddWithValue("@Origin", trip.Origin);
        command.Parameters.AddWithValue("@Destination", trip.Destination);
        command.Parameters.AddWithValue("@Notes", trip.Notes);
        trip.Id = Convert.ToInt32(await command.ExecuteScalarAsync());

        var deleteStops = connection.CreateCommand();
        deleteStops.Transaction = transaction;
        deleteStops.CommandText = "DELETE FROM TripStops WHERE TripId = @TripId;";
        deleteStops.Parameters.AddWithValue("@TripId", trip.Id);
        await deleteStops.ExecuteNonQueryAsync();

        foreach (var stop in stops.Where(s => !string.IsNullOrWhiteSpace(s.Location)))
        {
            var stopCommand = connection.CreateCommand();
            stopCommand.Transaction = transaction;
            stopCommand.CommandText =
                """
                INSERT INTO TripStops (TripId, StopOrder, Location, Notes)
                VALUES (@TripId, @StopOrder, @Location, @Notes);
                """;
            stopCommand.Parameters.AddWithValue("@TripId", trip.Id);
            stopCommand.Parameters.AddWithValue("@StopOrder", stop.StopOrder);
            stopCommand.Parameters.AddWithValue("@Location", stop.Location);
            stopCommand.Parameters.AddWithValue("@Notes", stop.Notes);
            await stopCommand.ExecuteNonQueryAsync();
        }

        await transaction.CommitAsync();
    }

    public async Task DeleteTripAsync(int tripId)
    {
        await using var connection = await OpenConnectionAsync();
        var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Trips WHERE Id = @Id;";
        command.Parameters.AddWithValue("@Id", tripId);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<List<Driver>> GetDriversAsync()
    {
        await using var connection = await OpenConnectionAsync();
        var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Name, IFNULL(Phone, ''), IFNULL(Email, ''), Status, IFNULL(Notes, '') FROM Drivers ORDER BY Name;";

        var drivers = new List<Driver>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            drivers.Add(new Driver
            {
                Id = GetInt(reader, 0),
                Name = GetString(reader, 1),
                Phone = GetString(reader, 2),
                Email = GetString(reader, 3),
                Status = GetString(reader, 4),
                Notes = GetString(reader, 5)
            });
        }

        return drivers;
    }

    public async Task SaveDriverAsync(Driver driver)
    {
        await using var connection = await OpenConnectionAsync();
        var command = connection.CreateCommand();
        if (driver.Id == 0)
        {
            command.CommandText =
                """
                INSERT INTO Drivers (Name, Phone, Email, Status, Notes)
                VALUES (@Name, @Phone, @Email, @Status, @Notes);
                SELECT last_insert_rowid();
                """;
        }
        else
        {
            command.CommandText =
                """
                UPDATE Drivers
                SET Name = @Name,
                    Phone = @Phone,
                    Email = @Email,
                    Status = @Status,
                    Notes = @Notes
                WHERE Id = @Id;
                SELECT @Id;
                """;
            command.Parameters.AddWithValue("@Id", driver.Id);
        }

        command.Parameters.AddWithValue("@Name", driver.Name);
        command.Parameters.AddWithValue("@Phone", driver.Phone);
        command.Parameters.AddWithValue("@Email", driver.Email);
        command.Parameters.AddWithValue("@Status", driver.Status);
        command.Parameters.AddWithValue("@Notes", driver.Notes);
        driver.Id = Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    public async Task DeleteDriverAsync(int driverId)
    {
        await using var connection = await OpenConnectionAsync();
        var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Drivers WHERE Id = @Id;";
        command.Parameters.AddWithValue("@Id", driverId);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<List<Vehicle>> GetVehiclesAsync()
    {
        await using var connection = await OpenConnectionAsync();
        var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Name, Type, Capacity, Status, IFNULL(Notes, '') FROM Vehicles ORDER BY Name;";

        var vehicles = new List<Vehicle>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            vehicles.Add(new Vehicle
            {
                Id = GetInt(reader, 0),
                Name = GetString(reader, 1),
                Type = GetString(reader, 2),
                Capacity = GetInt(reader, 3),
                Status = GetString(reader, 4),
                Notes = GetString(reader, 5)
            });
        }

        return vehicles;
    }

    public async Task SaveVehicleAsync(Vehicle vehicle)
    {
        await using var connection = await OpenConnectionAsync();
        var command = connection.CreateCommand();
        if (vehicle.Id == 0)
        {
            command.CommandText =
                """
                INSERT INTO Vehicles (Name, Type, Capacity, Status, Notes)
                VALUES (@Name, @Type, @Capacity, @Status, @Notes);
                SELECT last_insert_rowid();
                """;
        }
        else
        {
            command.CommandText =
                """
                UPDATE Vehicles
                SET Name = @Name,
                    Type = @Type,
                    Capacity = @Capacity,
                    Status = @Status,
                    Notes = @Notes
                WHERE Id = @Id;
                SELECT @Id;
                """;
            command.Parameters.AddWithValue("@Id", vehicle.Id);
        }

        command.Parameters.AddWithValue("@Name", vehicle.Name);
        command.Parameters.AddWithValue("@Type", vehicle.Type);
        command.Parameters.AddWithValue("@Capacity", vehicle.Capacity);
        command.Parameters.AddWithValue("@Status", vehicle.Status);
        command.Parameters.AddWithValue("@Notes", vehicle.Notes);
        vehicle.Id = Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    public async Task DeleteVehicleAsync(int vehicleId)
    {
        await using var connection = await OpenConnectionAsync();
        var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Vehicles WHERE Id = @Id;";
        command.Parameters.AddWithValue("@Id", vehicleId);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<List<Invoice>> GetInvoicesAsync()
    {
        await using var connection = await OpenConnectionAsync();
        var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT i.Id, i.BookingId, i.InvoiceNumber, c.Name, i.TotalAmount, i.DepositAmount, i.AmountPaid,
                   i.BalanceAmount, i.Status, i.IssuedAt, i.DueAt, IFNULL(i.Notes, '')
            FROM Invoices i
            INNER JOIN Bookings b ON b.Id = i.BookingId
            INNER JOIN Customers c ON c.Id = b.CustomerId
            ORDER BY datetime(i.IssuedAt) DESC;
            """;

        var invoices = new List<Invoice>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            invoices.Add(new Invoice
            {
                Id = GetInt(reader, 0),
                BookingId = GetInt(reader, 1),
                InvoiceNumber = GetString(reader, 2),
                CustomerName = GetString(reader, 3),
                TotalAmount = GetDecimal(reader, 4),
                DepositAmount = GetDecimal(reader, 5),
                AmountPaid = GetDecimal(reader, 6),
                BalanceAmount = GetDecimal(reader, 7),
                Status = GetString(reader, 8),
                IssuedAt = GetDateTime(reader, 9),
                DueAt = GetDateTime(reader, 10),
                Notes = GetString(reader, 11)
            });
        }

        return invoices;
    }

    public async Task<int> GenerateInvoiceFromBookingAsync(int bookingId)
    {
        await using var connection = await OpenConnectionAsync();

        var existingCommand = connection.CreateCommand();
        existingCommand.CommandText = "SELECT Id FROM Invoices WHERE BookingId = @BookingId LIMIT 1;";
        existingCommand.Parameters.AddWithValue("@BookingId", bookingId);
        var existing = await existingCommand.ExecuteScalarAsync();
        if (existing is not null)
        {
            return Convert.ToInt32(existing);
        }

        var bookingCommand = connection.CreateCommand();
        bookingCommand.CommandText =
            """
            SELECT b.Amount, b.DepositAmount, b.StartTime
            FROM Bookings b
            WHERE b.Id = @BookingId;
            """;
        bookingCommand.Parameters.AddWithValue("@BookingId", bookingId);

        decimal amount = 0m;
        decimal deposit = 0m;
        DateTime startTime = DateTime.Now.AddDays(7);

        await using (var reader = await bookingCommand.ExecuteReaderAsync())
        {
            if (await reader.ReadAsync())
            {
                amount = GetDecimal(reader, 0);
                deposit = GetDecimal(reader, 1);
                startTime = GetDateTime(reader, 2);
            }
        }

        var invoiceNumber = $"INV-{DateTime.Now:yyyyMMdd}-{bookingId:D4}";
        var amountPaid = deposit;
        var balance = Math.Max(0m, amount - amountPaid);
        var status = balance == 0m ? "Paid" : amountPaid > 0m ? "Partial" : "Unpaid";

        var insertCommand = connection.CreateCommand();
        insertCommand.CommandText =
            """
            INSERT INTO Invoices
                (BookingId, InvoiceNumber, TotalAmount, DepositAmount, AmountPaid, BalanceAmount, Status, IssuedAt, DueAt, Notes)
            VALUES
                (@BookingId, @InvoiceNumber, @TotalAmount, @DepositAmount, @AmountPaid, @BalanceAmount, @Status, @IssuedAt, @DueAt, @Notes);
            SELECT last_insert_rowid();
            """;
        insertCommand.Parameters.AddWithValue("@BookingId", bookingId);
        insertCommand.Parameters.AddWithValue("@InvoiceNumber", invoiceNumber);
        insertCommand.Parameters.AddWithValue("@TotalAmount", amount);
        insertCommand.Parameters.AddWithValue("@DepositAmount", deposit);
        insertCommand.Parameters.AddWithValue("@AmountPaid", amountPaid);
        insertCommand.Parameters.AddWithValue("@BalanceAmount", balance);
        insertCommand.Parameters.AddWithValue("@Status", status);
        insertCommand.Parameters.AddWithValue("@IssuedAt", ToIso(DateTime.Now));
        insertCommand.Parameters.AddWithValue("@DueAt", ToIso(startTime.Date.AddDays(-1)));
        insertCommand.Parameters.AddWithValue("@Notes", "Generated from booking.");
        return Convert.ToInt32(await insertCommand.ExecuteScalarAsync());
    }

    public async Task SaveInvoiceAsync(Invoice invoice)
    {
        invoice.BalanceAmount = Math.Max(0m, invoice.TotalAmount - invoice.AmountPaid);
        invoice.Status = invoice.BalanceAmount == 0m ? "Paid" : invoice.AmountPaid > 0m ? "Partial" : "Unpaid";

        await using var connection = await OpenConnectionAsync();
        var command = connection.CreateCommand();
        command.CommandText =
            """
            UPDATE Invoices
            SET TotalAmount = @TotalAmount,
                DepositAmount = @DepositAmount,
                AmountPaid = @AmountPaid,
                BalanceAmount = @BalanceAmount,
                Status = @Status,
                DueAt = @DueAt,
                Notes = @Notes
            WHERE Id = @Id;
            """;
        command.Parameters.AddWithValue("@Id", invoice.Id);
        command.Parameters.AddWithValue("@TotalAmount", invoice.TotalAmount);
        command.Parameters.AddWithValue("@DepositAmount", invoice.DepositAmount);
        command.Parameters.AddWithValue("@AmountPaid", invoice.AmountPaid);
        command.Parameters.AddWithValue("@BalanceAmount", invoice.BalanceAmount);
        command.Parameters.AddWithValue("@Status", invoice.Status);
        command.Parameters.AddWithValue("@DueAt", ToIso(invoice.DueAt));
        command.Parameters.AddWithValue("@Notes", invoice.Notes);
        await command.ExecuteNonQueryAsync();
    }

    public async Task DeleteInvoiceAsync(int invoiceId)
    {
        await using var connection = await OpenConnectionAsync();
        var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Invoices WHERE Id = @Id;";
        command.Parameters.AddWithValue("@Id", invoiceId);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<List<Payment>> GetPaymentsAsync(int invoiceId)
    {
        await using var connection = await OpenConnectionAsync();
        var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT Id, InvoiceId, Amount, PaidAt, Method, IFNULL(Notes, '')
            FROM Payments
            WHERE InvoiceId = @InvoiceId
            ORDER BY datetime(PaidAt) DESC;
            """;
        command.Parameters.AddWithValue("@InvoiceId", invoiceId);

        var payments = new List<Payment>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            payments.Add(new Payment
            {
                Id = GetInt(reader, 0),
                InvoiceId = GetInt(reader, 1),
                Amount = GetDecimal(reader, 2),
                PaidAt = GetDateTime(reader, 3),
                Method = GetString(reader, 4),
                Notes = GetString(reader, 5)
            });
        }

        return payments;
    }

    public async Task AddPaymentAsync(int invoiceId, decimal amount, string method, string notes)
    {
        await using var connection = await OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        var insertCommand = connection.CreateCommand();
        insertCommand.Transaction = transaction;
        insertCommand.CommandText =
            """
            INSERT INTO Payments (InvoiceId, Amount, PaidAt, Method, Notes)
            VALUES (@InvoiceId, @Amount, @PaidAt, @Method, @Notes);
            """;
        insertCommand.Parameters.AddWithValue("@InvoiceId", invoiceId);
        insertCommand.Parameters.AddWithValue("@Amount", amount);
        insertCommand.Parameters.AddWithValue("@PaidAt", ToIso(DateTime.Now));
        insertCommand.Parameters.AddWithValue("@Method", method);
        insertCommand.Parameters.AddWithValue("@Notes", notes);
        await insertCommand.ExecuteNonQueryAsync();

        var selectInvoice = connection.CreateCommand();
        selectInvoice.Transaction = transaction;
        selectInvoice.CommandText = "SELECT TotalAmount, AmountPaid FROM Invoices WHERE Id = @InvoiceId;";
        selectInvoice.Parameters.AddWithValue("@InvoiceId", invoiceId);

        decimal total = 0m;
        decimal currentPaid = 0m;
        await using (var reader = await selectInvoice.ExecuteReaderAsync())
        {
            if (await reader.ReadAsync())
            {
                total = GetDecimal(reader, 0);
                currentPaid = GetDecimal(reader, 1);
            }
        }

        var newPaid = currentPaid + amount;
        var balance = Math.Max(0m, total - newPaid);
        var status = balance == 0m ? "Paid" : newPaid > 0m ? "Partial" : "Unpaid";

        var updateInvoice = connection.CreateCommand();
        updateInvoice.Transaction = transaction;
        updateInvoice.CommandText =
            """
            UPDATE Invoices
            SET AmountPaid = @AmountPaid,
                BalanceAmount = @BalanceAmount,
                Status = @Status
            WHERE Id = @InvoiceId;
            """;
        updateInvoice.Parameters.AddWithValue("@InvoiceId", invoiceId);
        updateInvoice.Parameters.AddWithValue("@AmountPaid", newPaid);
        updateInvoice.Parameters.AddWithValue("@BalanceAmount", balance);
        updateInvoice.Parameters.AddWithValue("@Status", status);
        await updateInvoice.ExecuteNonQueryAsync();

        await transaction.CommitAsync();
    }

    public async Task<PricingSettings> GetPricingSettingsAsync()
    {
        await using var connection = await OpenConnectionAsync();
        var command = connection.CreateCommand();
        command.CommandText = "SELECT Key, Value FROM Settings;";

        var settings = new PricingSettings();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var key = GetString(reader, 0);
            var value = GetString(reader, 1);
            if (!decimal.TryParse(value, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var numericValue))
            {
                continue;
            }

            switch (key)
            {
                case "BaseRate":
                    settings.BaseRate = numericValue;
                    break;
                case "PerHourRate":
                    settings.PerHourRate = numericValue;
                    break;
                case "PerMileRate":
                    settings.PerMileRate = numericValue;
                    break;
                case "FuelSurchargePercent":
                    settings.FuelSurchargePercent = numericValue;
                    break;
                case "GratuityPercent":
                    settings.GratuityPercent = numericValue;
                    break;
                case "TaxRate":
                    settings.TaxRate = numericValue;
                    break;
                case "ExtraFees":
                    settings.ExtraFees = numericValue;
                    break;
            }
        }

        return settings;
    }

    public async Task SavePricingSettingsAsync(PricingSettings settings)
    {
        await using var connection = await OpenConnectionAsync();
        await UpsertSettingAsync(connection, "BaseRate", settings.BaseRate.ToString(System.Globalization.CultureInfo.InvariantCulture));
        await UpsertSettingAsync(connection, "PerHourRate", settings.PerHourRate.ToString(System.Globalization.CultureInfo.InvariantCulture));
        await UpsertSettingAsync(connection, "PerMileRate", settings.PerMileRate.ToString(System.Globalization.CultureInfo.InvariantCulture));
        await UpsertSettingAsync(connection, "FuelSurchargePercent", settings.FuelSurchargePercent.ToString(System.Globalization.CultureInfo.InvariantCulture));
        await UpsertSettingAsync(connection, "GratuityPercent", settings.GratuityPercent.ToString(System.Globalization.CultureInfo.InvariantCulture));
        await UpsertSettingAsync(connection, "TaxRate", settings.TaxRate.ToString(System.Globalization.CultureInfo.InvariantCulture));
        await UpsertSettingAsync(connection, "ExtraFees", settings.ExtraFees.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    public async Task<List<SearchResult>> SearchAsync(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return [];
        }

        await using var connection = await OpenConnectionAsync();
        var like = $"%{query.Trim()}%";
        var results = new List<SearchResult>();

        results.AddRange(await SearchTableAsync(
            connection,
            "Customers",
            "SELECT 'Customer', Name, IFNULL(Organization, '') FROM Customers WHERE Name LIKE @Like OR Organization LIKE @Like LIMIT 5;",
            like));

        results.AddRange(await SearchTableAsync(
            connection,
            "Quotes",
            "SELECT 'Quote', VehicleType, Status FROM Quotes WHERE VehicleType LIKE @Like OR Status LIKE @Like LIMIT 5;",
            like));

        results.AddRange(await SearchTableAsync(
            connection,
            "Trips",
            "SELECT 'Trip', Title, IFNULL(Origin, '') || ' -> ' || IFNULL(Destination, '') FROM Trips WHERE Title LIKE @Like OR Origin LIKE @Like OR Destination LIKE @Like LIMIT 5;",
            like));

        results.AddRange(await SearchTableAsync(
            connection,
            "Drivers",
            "SELECT 'Driver', Name, Status FROM Drivers WHERE Name LIKE @Like OR Status LIKE @Like LIMIT 5;",
            like));

        results.AddRange(await SearchTableAsync(
            connection,
            "Vehicles",
            "SELECT 'Vehicle', Name, Type FROM Vehicles WHERE Name LIKE @Like OR Type LIKE @Like LIMIT 5;",
            like));

        return results;
    }

    private async Task<List<SearchResult>> SearchTableAsync(SqliteConnection connection, string module, string sql, string like)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("@Like", like);

        var items = new List<SearchResult>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            items.Add(new SearchResult
            {
                Module = module,
                Title = GetString(reader, 1),
                Subtitle = GetString(reader, 2)
            });
        }

        return items;
    }

    private async Task<List<Booking>> ReadBookingsAsync(SqliteCommand command)
    {
        var bookings = new List<Booking>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            bookings.Add(new Booking
            {
                Id = GetInt(reader, 0),
                QuoteId = GetNullableInt(reader, 1),
                CustomerId = GetInt(reader, 2),
                CustomerName = GetString(reader, 3),
                TripId = GetNullableInt(reader, 4),
                CreatedAt = GetDateTime(reader, 5),
                StartTime = GetDateTime(reader, 6),
                EndTime = GetDateTime(reader, 7),
                Amount = GetDecimal(reader, 8),
                DepositAmount = GetDecimal(reader, 9),
                BalanceAmount = GetDecimal(reader, 10),
                Status = GetString(reader, 11),
                Notes = GetString(reader, 12)
            });
        }

        return bookings;
    }

    private async Task<List<Trip>> ReadTripsAsync(SqliteCommand command)
    {
        var trips = new List<Trip>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            trips.Add(new Trip
            {
                Id = GetInt(reader, 0),
                BookingId = GetNullableInt(reader, 1),
                CustomerId = GetInt(reader, 2),
                CustomerName = GetString(reader, 3),
                Title = GetString(reader, 4),
                StartTime = GetDateTime(reader, 5),
                EndTime = GetDateTime(reader, 6),
                Status = GetString(reader, 7),
                DriverId = GetNullableInt(reader, 8),
                DriverName = GetString(reader, 9),
                VehicleId = GetNullableInt(reader, 10),
                VehicleName = GetString(reader, 11),
                Origin = GetString(reader, 12),
                Destination = GetString(reader, 13),
                Notes = GetString(reader, 14)
            });
        }

        return trips;
    }

    private async Task EnsureSeedDataAsync(SqliteConnection connection)
    {
        await EnsureDefaultSettingsAsync(connection);

        var countCommand = connection.CreateCommand();
        countCommand.CommandText = "SELECT COUNT(*) FROM Customers;";
        var count = Convert.ToInt32(await countCommand.ExecuteScalarAsync());
        if (count > 0)
        {
            return;
        }

        var customers = new[]
        {
            ("Acme Logistics", "555-0100", "dispatch@acme.com", "Acme", "Priority account"),
            ("Northwind Events", "555-0148", "events@northwind.com", "Northwind", "Airport transfers"),
            ("City Health", "555-0119", "ops@cityhealth.com", "City Health", "Recurring VIP transport")
        };

        foreach (var customer in customers)
        {
            var command = connection.CreateCommand();
            command.CommandText =
                """
                INSERT INTO Customers (Name, Phone, Email, Organization, Notes)
                VALUES (@Name, @Phone, @Email, @Organization, @Notes);
                """;
            command.Parameters.AddWithValue("@Name", customer.Item1);
            command.Parameters.AddWithValue("@Phone", customer.Item2);
            command.Parameters.AddWithValue("@Email", customer.Item3);
            command.Parameters.AddWithValue("@Organization", customer.Item4);
            command.Parameters.AddWithValue("@Notes", customer.Item5);
            await command.ExecuteNonQueryAsync();
        }

        var drivers = new[]
        {
            ("James Porter", "555-0133", "james@fleetops.local", "Available", "Airport specialist"),
            ("Nina Shah", "555-0134", "nina@fleetops.local", "Available", "Executive routes")
        };

        foreach (var driver in drivers)
        {
            var command = connection.CreateCommand();
            command.CommandText =
                """
                INSERT INTO Drivers (Name, Phone, Email, Status, Notes)
                VALUES (@Name, @Phone, @Email, @Status, @Notes);
                """;
            command.Parameters.AddWithValue("@Name", driver.Item1);
            command.Parameters.AddWithValue("@Phone", driver.Item2);
            command.Parameters.AddWithValue("@Email", driver.Item3);
            command.Parameters.AddWithValue("@Status", driver.Item4);
            command.Parameters.AddWithValue("@Notes", driver.Item5);
            await command.ExecuteNonQueryAsync();
        }

        var vehicles = new[]
        {
            ("Lincoln Navigator", "SUV", 6, "Available", "Black exterior"),
            ("Mercedes Sprinter", "Van", 10, "Available", "Large group shuttle"),
            ("Cadillac CT6", "Sedan", 3, "Maintenance", "Back-up executive sedan")
        };

        foreach (var vehicle in vehicles)
        {
            var command = connection.CreateCommand();
            command.CommandText =
                """
                INSERT INTO Vehicles (Name, Type, Capacity, Status, Notes)
                VALUES (@Name, @Type, @Capacity, @Status, @Notes);
                """;
            command.Parameters.AddWithValue("@Name", vehicle.Item1);
            command.Parameters.AddWithValue("@Type", vehicle.Item2);
            command.Parameters.AddWithValue("@Capacity", vehicle.Item3);
            command.Parameters.AddWithValue("@Status", vehicle.Item4);
            command.Parameters.AddWithValue("@Notes", vehicle.Item5);
            await command.ExecuteNonQueryAsync();
        }

        var now = DateTime.Now;
        var quoteCommand = connection.CreateCommand();
        quoteCommand.CommandText =
            """
            INSERT INTO Quotes
                (CustomerId, Hours, Miles, VehicleType, BaseRate, PerHourRate, PerMileRate, FuelSurchargePercent,
                 GratuityPercent, ExtraFees, TaxRate, SubTotal, Total, Status, CreatedAt, Notes)
            VALUES
                (1, 4, 72, 'SUV', 95, 65, 3.25, 7, 18, 35, 8.25, 640.36, 693.19, 'Sent', @CreatedAt, 'Downtown conference run');
            """;
        quoteCommand.Parameters.AddWithValue("@CreatedAt", ToIso(now.AddDays(-3)));
        await quoteCommand.ExecuteNonQueryAsync();

        var bookingCommand = connection.CreateCommand();
        bookingCommand.CommandText =
            """
            INSERT INTO Bookings
                (QuoteId, CustomerId, TripId, CreatedAt, StartTime, EndTime, Amount, DepositAmount, BalanceAmount, Status, Notes)
            VALUES
                (1, 1, 1, @CreatedAt, @StartTime, @EndTime, 693.19, 200, 493.19, 'Confirmed', 'VIP airport pickup');
            """;
        bookingCommand.Parameters.AddWithValue("@CreatedAt", ToIso(now.AddDays(-2)));
        bookingCommand.Parameters.AddWithValue("@StartTime", ToIso(now.AddDays(1).Date.AddHours(10)));
        bookingCommand.Parameters.AddWithValue("@EndTime", ToIso(now.AddDays(1).Date.AddHours(14)));
        await bookingCommand.ExecuteNonQueryAsync();

        var tripCommand = connection.CreateCommand();
        tripCommand.CommandText =
            """
            INSERT INTO Trips
                (Id, BookingId, CustomerId, Title, StartTime, EndTime, Status, DriverId, VehicleId, Origin, Destination, Notes)
            VALUES
                (1, 1, 1, 'Acme Airport Transfer', @StartTime, @EndTime, 'Confirmed', 1, 1, 'JFK', 'Midtown Hotel', 'Meet-and-greet service');
            """;
        tripCommand.Parameters.AddWithValue("@StartTime", ToIso(now.AddDays(1).Date.AddHours(10)));
        tripCommand.Parameters.AddWithValue("@EndTime", ToIso(now.AddDays(1).Date.AddHours(14)));
        await tripCommand.ExecuteNonQueryAsync();

        var stopCommand = connection.CreateCommand();
        stopCommand.CommandText =
            """
            INSERT INTO TripStops (TripId, StopOrder, Location, Notes)
            VALUES
                (1, 1, 'Terminal 4', 'Meet passenger at baggage claim'),
                (1, 2, 'Midtown Hotel', 'Primary drop-off');
            """;
        await stopCommand.ExecuteNonQueryAsync();

        var invoiceCommand = connection.CreateCommand();
        invoiceCommand.CommandText =
            """
            INSERT INTO Invoices
                (BookingId, InvoiceNumber, TotalAmount, DepositAmount, AmountPaid, BalanceAmount, Status, IssuedAt, DueAt, Notes)
            VALUES
                (1, 'INV-20260323-0001', 693.19, 200, 200, 493.19, 'Partial', @IssuedAt, @DueAt, 'Seed invoice');
            """;
        invoiceCommand.Parameters.AddWithValue("@IssuedAt", ToIso(now.AddDays(-1)));
        invoiceCommand.Parameters.AddWithValue("@DueAt", ToIso(now.AddDays(6)));
        await invoiceCommand.ExecuteNonQueryAsync();

        var paymentCommand = connection.CreateCommand();
        paymentCommand.CommandText =
            """
            INSERT INTO Payments (InvoiceId, Amount, PaidAt, Method, Notes)
            VALUES (1, 200, @PaidAt, 'Card', 'Initial deposit');
            """;
        paymentCommand.Parameters.AddWithValue("@PaidAt", ToIso(now.AddDays(-1)));
        await paymentCommand.ExecuteNonQueryAsync();
    }

    private async Task EnsureDefaultSettingsAsync(SqliteConnection connection)
    {
        var defaults = new Dictionary<string, string>
        {
            ["BaseRate"] = "95",
            ["PerHourRate"] = "65",
            ["PerMileRate"] = "3.25",
            ["FuelSurchargePercent"] = "7",
            ["GratuityPercent"] = "18",
            ["TaxRate"] = "8.25",
            ["ExtraFees"] = "0"
        };

        foreach (var pair in defaults)
        {
            await EnsureSettingExistsAsync(connection, pair.Key, pair.Value);
        }
    }

    private static async Task EnsureSettingExistsAsync(SqliteConnection connection, string key, string value)
    {
        var command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT OR IGNORE INTO Settings (Key, Value, UpdatedAt)
            VALUES (@Key, @Value, @UpdatedAt);
            """;
        command.Parameters.AddWithValue("@Key", key);
        command.Parameters.AddWithValue("@Value", value);
        command.Parameters.AddWithValue("@UpdatedAt", ToIso(DateTime.Now));
        await command.ExecuteNonQueryAsync();
    }

    private static async Task UpsertSettingAsync(SqliteConnection connection, string key, string value)
    {
        var command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO Settings (Key, Value, UpdatedAt)
            VALUES (@Key, @Value, @UpdatedAt)
            ON CONFLICT(Key) DO UPDATE SET
                Value = excluded.Value,
                UpdatedAt = excluded.UpdatedAt;
            """;
        command.Parameters.AddWithValue("@Key", key);
        command.Parameters.AddWithValue("@Value", value);
        command.Parameters.AddWithValue("@UpdatedAt", ToIso(DateTime.Now));
        await command.ExecuteNonQueryAsync();
    }

    private async Task<SqliteConnection> OpenConnectionAsync()
    {
        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        var command = connection.CreateCommand();
        command.CommandText = "PRAGMA foreign_keys = ON;";
        await command.ExecuteNonQueryAsync();
        return connection;
    }

    private static string ToIso(DateTime value) => value.ToString("O");

    private static string GetString(SqliteDataReader reader, int ordinal) => reader.IsDBNull(ordinal) ? string.Empty : Convert.ToString(reader.GetValue(ordinal)) ?? string.Empty;

    private static int GetInt(SqliteDataReader reader, int ordinal) => reader.IsDBNull(ordinal) ? 0 : Convert.ToInt32(reader.GetValue(ordinal));

    private static int? GetNullableInt(SqliteDataReader reader, int ordinal) => reader.IsDBNull(ordinal) ? null : Convert.ToInt32(reader.GetValue(ordinal));

    private static decimal GetDecimal(SqliteDataReader reader, int ordinal) => reader.IsDBNull(ordinal) ? 0m : Convert.ToDecimal(reader.GetValue(ordinal));

    private static DateTime GetDateTime(SqliteDataReader reader, int ordinal)
    {
        if (reader.IsDBNull(ordinal))
        {
            return DateTime.Now;
        }

        return DateTime.TryParse(Convert.ToString(reader.GetValue(ordinal)), out var parsed) ? parsed : DateTime.Now;
    }
}
