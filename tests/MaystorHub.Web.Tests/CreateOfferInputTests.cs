using System.ComponentModel.DataAnnotations;
using System.Globalization;
using MaystorHub.Web.Models;
using Xunit;

namespace MaystorHub.Web.Tests;

public sealed class CreateOfferInputTests
{
    [Theory]
    [InlineData("0.01", 1)]
    [InlineData("125.50", 3)]
    [InlineData("1000000", 365)]
    public void AcceptsValidPriceAndDuration(string price, int days)
    {
        var offer = ValidOffer();
        offer.ProposedPrice = decimal.Parse(price, CultureInfo.InvariantCulture);
        offer.EstimatedDays = days;

        Assert.Empty(Validate(offer));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("1000000.01")]
    [InlineData("125.501")]
    public void RejectsPriceOutsideTheLimitsOrWithTooManyDecimalPlaces(string price)
    {
        var offer = ValidOffer();
        offer.ProposedPrice = decimal.Parse(price, CultureInfo.InvariantCulture);

        Assert.Contains(Validate(offer), error => error.MemberNames.Contains(nameof(offer.ProposedPrice)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(366)]
    public void RejectsMissingOrOutOfRangeDuration(int? days)
    {
        var offer = ValidOffer();
        offer.EstimatedDays = days;

        Assert.Contains(Validate(offer), error => error.MemberNames.Contains(nameof(offer.EstimatedDays)));
    }

    [Fact]
    public void RejectsMessagePaddedToTheMinimumLength()
    {
        var offer = ValidOffer();
        offer.Message = "  кратко  ";

        Assert.Contains(Validate(offer), error => error.MemberNames.Contains(nameof(offer.Message)));
    }

    [Fact]
    public void AcceptsDecimalPriceWithBulgarianCulture()
    {
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("bg-BG");
            Assert.Empty(Validate(ValidOffer()));
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    private static CreateOfferInput ValidOffer() => new()
    {
        ProposedPrice = 125.50m,
        EstimatedDays = 3,
        Message = "Цената включва материалите и монтажа."
    };

    private static List<ValidationResult> Validate(CreateOfferInput offer)
    {
        var errors = new List<ValidationResult>();
        Validator.TryValidateObject(offer, new ValidationContext(offer), errors, validateAllProperties: true);
        return errors;
    }
}
