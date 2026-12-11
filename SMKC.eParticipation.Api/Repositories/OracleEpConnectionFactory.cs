using System;
using System.Configuration;
using Oracle.ManagedDataAccess.Client;

namespace SMKC.eParticipation.Api.Repositories
{
    public sealed class OracleEpConnectionFactory
    {
        private readonly string _connectionString;

        public OracleEpConnectionFactory()
        {
            var connection = ConfigurationManager.ConnectionStrings["OracleEpDb"];
            if (connection == null)
            {
                throw new InvalidOperationException("OracleEpDb connection string is not configured");
            }

            _connectionString = connection.ConnectionString;
        }

        public OracleConnection Create()
        {
            return new OracleConnection(_connectionString);
        }
    }
}
