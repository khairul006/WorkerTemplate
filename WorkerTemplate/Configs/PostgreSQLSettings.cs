using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WorkerTemplate.Configs;

public class PostgreSQLSettings
{
    // PostgreSQL settings
    public required string Host { get; set; }
    public int Port { get; set; } = 5432; // Default PostgreSQL port
    public required string Username { get; set; }
    public required string Password { get; set; }
    public required string Database { get; set; }
    public required string Schema { get; set; } = "public"; // optional schema setting, default to "public" if not provided
    public required string SslMode { get; set; }
}