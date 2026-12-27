using ContactsApi.Controllers;
using ContactsApi.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace ContactsApi.Tests
{
    /// <summary>The REST controllers, over a mocked Utilities.</summary>
    public class ControllersTests
    {
        // The connection string is never opened: every call the controllers
        // make is set up on the mock.
        private readonly Mock<Utilities> _utilities = new(
            new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { { "ConnectionStrings:DefaultConnection", "DataSource=:memory:" } })
                .Build(),
            new Mock<ILogger<Utilities>>().Object);

        private static ContactDto Ada() => new() { Uid = 7, FirstName = "Ada", LastName = "Lovelace", PrefixId = 2, SuffixId = 1 };

        private static PersonRequestDto Person() => new()
        {
            FirstName = "Ada",
            LastName = "Lovelace",
            PrefixId = 2,
            SuffixId = 1,
            Address = "12 St James's Square",
            City = "London",
            State = "LN",
            Zip = "10001",
        };

        [Fact]
        public async Task GetAllContactsReturnsThemAll()
        {
            _utilities.Setup(u => u.GetAllContactsAsync()).ReturnsAsync(new List<ContactDto> { Ada() });
            var result = await new ContactsController(_utilities.Object).GetAllContacts();
            var ok = Assert.IsType<OkObjectResult>(result.Result);
            var contacts = Assert.IsAssignableFrom<IEnumerable<ContactDto>>(ok.Value);
            Assert.Equal("Ada", Assert.Single(contacts).FirstName);
        }

        [Fact]
        public async Task GetContactReturnsTheContact()
        {
            _utilities.Setup(u => u.GetContactAsync(7)).ReturnsAsync(Ada());
            var result = await new ContactsController(_utilities.Object).GetContact(7);
            var ok = Assert.IsType<OkObjectResult>(result.Result);
            Assert.Equal(7, Assert.IsType<ContactDto>(ok.Value).Uid);
        }

        [Fact]
        public async Task GetContactOfAnUnknownUidIsNotFound()
        {
            _utilities.Setup(u => u.GetContactAsync(8)).ReturnsAsync((ContactDto?)null);
            var result = await new ContactsController(_utilities.Object).GetContact(8);
            Assert.IsType<NotFoundResult>(result.Result);
        }

        [Fact]
        public async Task UpdateContactSavesEveryField()
        {
            var result = await new ContactsController(_utilities.Object).UpdateContact(7, Person());
            Assert.IsType<NoContentResult>(result);
            _utilities.Verify(u => u.UpdateContactAsync(7, "Ada", "Lovelace", 2, 1, "12 St James's Square", "London", "LN", "10001"), Times.Once);
        }

        [Fact]
        public async Task InsertContactSavesEveryFieldAndPointsToTheList()
        {
            var result = await new ContactsController(_utilities.Object).InsertContact(Person());
            var created = Assert.IsType<CreatedAtActionResult>(result);
            Assert.Equal(nameof(ContactsController.GetAllContacts), created.ActionName);
            _utilities.Verify(u => u.InsertContactAsync("Ada", "Lovelace", 2, 1, "12 St James's Square", "London", "LN", "10001"), Times.Once);
        }

        [Fact]
        public async Task MissingBodyIsABadRequest()
        {
            var controller = new ContactsController(_utilities.Object);
            Assert.IsType<BadRequestObjectResult>(await controller.UpdateContact(7, null!));
            Assert.IsType<BadRequestObjectResult>(await controller.InsertContact(null!));
            _utilities.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task LookupsReturnPrefixesAndSuffixes()
        {
            _utilities.Setup(u => u.GetPrefixesAsync()).ReturnsAsync(new List<LookupDto> { new() { Id = 1, Description = "Mr." } });
            _utilities.Setup(u => u.GetSuffixesAsync()).ReturnsAsync(new List<LookupDto> { new() { Id = 1, Description = "Jr." } });
            var controller = new LookupsController(_utilities.Object);
            var prefixes = Assert.IsType<OkObjectResult>((await controller.GetPrefixes()).Result);
            var suffixes = Assert.IsType<OkObjectResult>((await controller.GetSuffixes()).Result);
            Assert.Equal("Mr.", Assert.Single(Assert.IsAssignableFrom<IEnumerable<LookupDto>>(prefixes.Value)).Description);
            Assert.Equal("Jr.", Assert.Single(Assert.IsAssignableFrom<IEnumerable<LookupDto>>(suffixes.Value)).Description);
        }
    }
}
