using Grpc.Net.Client;
using System; // Needed for Uri
using ContactsApi.Grpc; // Namespace for generated gRPC client code (from .proto files)
using System.Configuration; // ConfigurationManager, for GrpcApiAddress in App.config

namespace Client // Corrected namespace
{
    /// <summary>
    /// The gRPC clients the console application talks to the API with. They
    /// connect on first use to the address in App.config (GrpcApiAddress),
    /// unless <see cref="Connect"/> was given a channel first.
    /// </summary>
    public static class ApiClient
    {
        private static GrpcChannel? _channel;
        private static ContactsService.ContactsServiceClient? _contactsClient;
        private static LookupsService.LookupsServiceClient? _lookupsClient;

        public static ContactsService.ContactsServiceClient ContactsClient
        {
            get
            {
                EnsureConnected();
                return _contactsClient!;
            }
        }

        public static LookupsService.LookupsServiceClient LookupsClient
        {
            get
            {
                EnsureConnected();
                return _lookupsClient!;
            }
        }

        /// <summary>Uses channel for every later call, in place of any earlier one.</summary>
        public static void Connect(GrpcChannel channel)
        {
            Shutdown();
            _channel = channel;
            _contactsClient = new ContactsService.ContactsServiceClient(channel);
            _lookupsClient = new LookupsService.LookupsServiceClient(channel);
        }

        /// <summary>Closes the channel; the next call connects again.</summary>
        public static void Shutdown()
        {
            _channel?.Dispose();
            _channel = null;
            _contactsClient = null;
            _lookupsClient = null;
        }

        private static void EnsureConnected()
        {
            if (_contactsClient == null || _lookupsClient == null)
            {
                Connect(GrpcChannel.ForAddress(ConfiguredAddress()));
            }
        }

        private static string ConfiguredAddress()
        {
            string? grpcAddress = ConfigurationManager.AppSettings["GrpcApiAddress"];
            if (string.IsNullOrEmpty(grpcAddress))
            {
                throw new InvalidOperationException("GrpcApiAddress is not configured in App.config.");
            }
            return grpcAddress;
        }
    }
}
