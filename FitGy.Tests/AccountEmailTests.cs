using FitGy.Services;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using NUnit.Framework;

namespace FitGy.Tests;

public class AccountEmailTests
{
    [Test]
    public void LinkUsesConfiguredOriginAndPreservesTheToken()
    {
        var service = new AccountEmail(Options.Create(new AccountEmailOptions
        {
            Host = "smtp.example.test",
            From = "accounts@example.test",
            PublicBaseUrl = "https://fitgy.example.test/account/"
        }));

        const string token = "A+2/==";
        const string email = "client+fitness@example.test";
        var link = new Uri(service.CreateLink("reset-password", email, token));
        var query = QueryHelpers.ParseQuery(link.Query);

        Assert.Multiple(() =>
        {
            Assert.That(link.GetLeftPart(UriPartial.Path),
                Is.EqualTo("https://fitgy.example.test/account/reset-password"));
            Assert.That(query["token"].ToString(), Is.EqualTo(token));
            Assert.That(query["email"].ToString(), Is.EqualTo(email));
        });
    }

    [TestCase("http://fitgy.example.test")]
    [TestCase("https://fitgy.example.test/?q=1")]
    [TestCase("https://user@fitgy.example.test")]
    public void InvalidPublicUrlsAreRejected(string url)
    {
        var service = new AccountEmail(Options.Create(new AccountEmailOptions
        {
            Host = "smtp.example.test",
            From = "accounts@example.test",
            PublicBaseUrl = url
        }));

        Assert.That(service.IsConfigured, Is.False);
    }
}
