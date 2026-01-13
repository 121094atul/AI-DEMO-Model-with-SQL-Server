using Microsoft.Data.SqlClient;
using Dapper;
using Microsoft.Extensions.Configuration;

namespace PMSAI.WEB.Services
{
    public class DatabaseService
    {
        private readonly string _connectionString;

        public DatabaseService(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("PMSConnection");

            // Fix common connection string issues
            _connectionString = FixConnectionString(_connectionString);
        }

        private string FixConnectionString(string connectionString)
        {
            if (string.IsNullOrEmpty(connectionString))
                return connectionString;

            // Fix common issues
            var fixedString = connectionString
                .Replace("UserId=", "User ID=", StringComparison.OrdinalIgnoreCase)
                .Replace("uid=", "User ID=", StringComparison.OrdinalIgnoreCase)
                .Replace("User=", "User ID=", StringComparison.OrdinalIgnoreCase)
                .Replace("Password=", "Password=", StringComparison.OrdinalIgnoreCase)
                .Replace("Pwd=", "Password=", StringComparison.OrdinalIgnoreCase)
                .Replace("TrustServerCertificate=True", "TrustServerCertificate=true", StringComparison.OrdinalIgnoreCase);

            return fixedString;
        }

        public SqlConnection CreateConnection()
        {
            try
            {
                return new SqlConnection(_connectionString);
            }
            catch (ArgumentException ex)
            {
                throw new ArgumentException($"Invalid connection string format: {ex.Message}\nConnection String: {_connectionString}", ex);
            }
        }

        public async Task<bool> TestConnectionAsync()
        {
            try
            {
                using var connection = CreateConnection();
                await connection.OpenAsync();

                // Test with a simple query
                var result = await connection.ExecuteScalarAsync<string>("SELECT @@VERSION");

                if (!string.IsNullOrEmpty(result))
                {
                    Console.WriteLine("✅ Database connection successful!");
                    Console.WriteLine($"SQL Server Version: {result.Substring(0, Math.Min(100, result.Length))}...");
                    return true;
                }

                return false;
            }
            catch (SqlException sqlEx)
            {
                Console.WriteLine($"❌ SQL Server Error: {sqlEx.Message}");
                Console.WriteLine($"Error Number: {sqlEx.Number}");
                return false;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Connection Error: {ex.Message}");
                return false;
            }
        }

        // Additional helper methods
        public string GetConnectionDetails()
        {
            try
            {
                var builder = new SqlConnectionStringBuilder(_connectionString);
                return $"Server: {builder.DataSource}, Database: {builder.InitialCatalog}, User: {builder.UserID}";
            }
            catch
            {
                return "Invalid connection string";
            }
        }

        public async Task<string> GetServerInfoAsync()
        {
            try
            {
                using var connection = CreateConnection();
                await connection.OpenAsync();

                var serverName = await connection.ExecuteScalarAsync<string>("SELECT @@SERVERNAME");
                var dbName = await connection.ExecuteScalarAsync<string>("SELECT DB_NAME()");

                return $"Server: {serverName}, Database: {dbName}";
            }
            catch
            {
                return "Could not retrieve server info";
            }
        }
    }
}