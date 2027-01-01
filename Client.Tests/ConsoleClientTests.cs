extern alias api;

using System.Text;
using System.Text.RegularExpressions;
using Client;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using ApiProgram = api::Program;
using Utilities = api::ContactsApi.Utilities;

namespace Client.Tests
{
    /// <summary>
    /// The console client's menu, driven with scripted input against the real
    /// ContactsApi running in-process on an in-memory SQLite database.
    /// Console input and output are process-wide, so these tests run one at
    /// a time (one collection).
    /// </summary>
    [Collection(nameof(ConsoleCollection))]
    public sealed class ConsoleClientTests : IClassFixture<WebApplicationFactory<ApiProgram>>, IAsyncLifetime
    {
        private readonly WebApplicationFactory<ApiProgram> _factory;

        public ConsoleClientTests(WebApplicationFactory<ApiProgram> factory)
        {
            _factory = factory.WithWebHostBuilder(builder =>
                builder.ConfigureAppConfiguration((_, config) =>
                    config.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        { "ConnectionStrings:DefaultConnection", "DataSource=file:clienttests?mode=memory&cache=shared" },
                    })));
        }

        public async Task InitializeAsync()
        {
            using var scope = _factory.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<Utilities>().ClearContactsAsync();
        }

        public Task DisposeAsync()
        {
            ApiClient.Shutdown();
            return Task.CompletedTask;
        }

        private void ConnectToApi()
        {
            var httpClient = _factory.CreateClient();
            ApiClient.Connect(GrpcChannel.ForAddress(httpClient.BaseAddress!, new GrpcChannelOptions { HttpClient = httpClient }));
        }

        /// <summary>Runs the menu loop on the given input lines; returns what it printed.</summary>
        private static async Task<string> RunMenu(params string[] lines)
        {
            var input = new StringReader(string.Join("\n", lines) + "\n");
            var output = new StringWriter(new StringBuilder());
            var originalIn = Console.In;
            var originalOut = Console.Out;
            Console.SetIn(input);
            Console.SetOut(output);
            try
            {
                await Program.RunClientOperations();
            }
            finally
            {
                Console.SetIn(originalIn);
                Console.SetOut(originalOut);
            }
            return output.ToString();
        }

        // Menu entries, as typed.
        private const string List = "1";
        private const string Get = "2";
        private const string Add = "3";
        private const string Update = "4";
        private const string Exit = "5";

        [Fact]
        public void ReconnectingReplacesBothClients()
        {
            ConnectToApi();
            var contacts = ApiClient.ContactsClient;
            var lookups = ApiClient.LookupsClient;
            Assert.Same(contacts, ApiClient.ContactsClient);
            Assert.Same(lookups, ApiClient.LookupsClient);

            ConnectToApi();
            Assert.NotSame(contacts, ApiClient.ContactsClient);
            Assert.NotSame(lookups, ApiClient.LookupsClient);
        }

        [Fact]
        public async Task ListingAnEmptyBookSaysSo()
        {
            ConnectToApi();
            var output = await RunMenu(List, Exit);
            Assert.Contains("No contacts found.", output);
        }

        /// <summary>Adds a contact through the menu and returns its UID, as the list shows it.</summary>
        private static async Task<(string Uid, string Output)> AddThroughMenu(params string[] answers)
        {
            var output = await RunMenu(new[] { Add }.Concat(answers).Append(List).Append(Exit).ToArray());
            var match = Regex.Match(output, @"UID: (\d+), Name: " + Regex.Escape(answers[0]));
            Assert.True(match.Success, "the added contact is listed");
            return (match.Groups[1].Value, output);
        }

        [Fact]
        public async Task AddedContactIsListedAndCanBeFetched()
        {
            ConnectToApi();
            var (uid, added) = await AddThroughMenu("Ada", "Lovelace", "2", "1", "12 St James's Square", "London", "LN", "10001");
            Assert.Contains("Available Prefixs:", added);
            Assert.Contains("2. Ms.", added);
            Assert.Contains("Success: Contact inserted successfully.", added);
            var fetched = await RunMenu(Get, uid, Exit);
            Assert.Contains($"UID: {uid}, Name: Ada Lovelace, Address: 12 St James's Square, City: London, State: LN, Zip: 10001", fetched);
        }

        [Fact]
        public async Task UpdateKeepsEmptyAnswersAndRetriesInvalidLookupIds()
        {
            ConnectToApi();
            var (uid, _) = await AddThroughMenu("Grace", "Hopper", "4", "1", "1 Navy Way", "Arlington", "VA", "22201");
            // Empty answers keep the current value; prefix 9 is not in the
            // list, so it is asked again.
            var output = await RunMenu(Update, uid, "", "Brewster Hopper", "9", "4", "", "", "", "", "22202", Get, uid, Exit);
            Assert.Contains("Invalid ID. Please choose from the list above.", output);
            Assert.Contains("Success: Contact updated successfully.", output);
            Assert.Contains($"UID: {uid}, Name: Grace Brewster Hopper, Address: 1 Navy Way, City: Arlington, State: VA, Zip: 22202", output);
        }

        [Fact]
        public async Task InvalidInputIsReportedAndTheMenuCarriesOn()
        {
            ConnectToApi();
            var output = await RunMenu("x", Get, "abc", Update, "-3", Get, "42", Exit);
            Assert.Contains("Invalid choice. Please try again.", output);
            Assert.Equal(2, CountOf(output, "Invalid UID."));
            Assert.Contains("gRPC Error (Status: NotFound): Contact with Uid 42 not found.", output);
        }

        [Fact]
        public async Task UnreachableApiIsReportedForEveryOperation()
        {
            // A channel to a port nothing listens on.
            ApiClient.Connect(GrpcChannel.ForAddress("http://127.0.0.1:9"));
            var output = await RunMenu(List, Add, "No", "Body", "", "", "", "", Exit);
            Assert.Contains("gRPC Error (Status: Unavailable)", output);
            Assert.Contains("Error fetching lookups (Status: Unavailable)", output);
            Assert.Contains("No Prefix options available.", output);
            Assert.Contains("No Suffix options available.", output);
        }

        [Fact]
        public async Task MainRunsTheMenuAndShutsDownWithoutWaitingForAKey()
        {
            ConnectToApi();
            var input = new StringReader(Exit + "\n");
            var output = new StringWriter(new StringBuilder());
            var originalIn = Console.In;
            var originalOut = Console.Out;
            Console.SetIn(input);
            Console.SetOut(output);
            try
            {
                await Program.Main(Array.Empty<string>());
            }
            finally
            {
                Console.SetIn(originalIn);
                Console.SetOut(originalOut);
            }
            Assert.Contains("Contacts Client Application", output.ToString());
        }

        [Fact]
        public void WithoutAConfiguredAddressTheClientsCannotConnect()
        {
            ApiClient.Shutdown();
            // The test host has no App.config, so there is no GrpcApiAddress.
            var error = Assert.Throws<InvalidOperationException>(() => ApiClient.ContactsClient);
            Assert.Contains("GrpcApiAddress", error.Message);
        }

        private static int CountOf(string text, string part)
        {
            int count = 0;
            for (int at = text.IndexOf(part, StringComparison.Ordinal); at >= 0; at = text.IndexOf(part, at + part.Length, StringComparison.Ordinal))
            {
                count++;
            }
            return count;
        }
    }

    [CollectionDefinition(nameof(ConsoleCollection), DisableParallelization = true)]
    public sealed class ConsoleCollection
    {
    }
}
