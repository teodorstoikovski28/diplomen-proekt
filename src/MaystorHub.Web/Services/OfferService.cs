using System.Data;
using MaystorHub.Web.Data;
using MaystorHub.Web.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MaystorHub.Web.Services;

public enum OfferSubmissionResult
{
    Created,
    NotApproved,
    RequestUnavailable,
    AlreadySubmitted
}

public sealed class OfferService(ApplicationDbContext db)
{
    public Task<int?> FindApprovedMasterIdAsync(string userId, CancellationToken cancellationToken) =>
        db.MasterProfiles
            .Where(profile => profile.UserId == userId && profile.Status == MasterProfileStatus.Approved)
            .Select(profile => (int?)profile.Id)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<List<OfferOpportunity>> ListAsync(int masterId, string userId, CancellationToken cancellationToken) =>
        Opportunities(masterId, userId).ToListAsync(cancellationToken);

    public Task<OfferOpportunity?> FindAsync(int requestId, int masterId, string userId, CancellationToken cancellationToken) =>
        Opportunities(masterId, userId).SingleOrDefaultAsync(request => request.Id == requestId, cancellationToken);

    public async Task<OfferSubmissionResult> SubmitAsync(
        int requestId,
        string userId,
        decimal price,
        int estimatedDays,
        string message,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, cancellationToken);

        var masterId = await FindApprovedMasterIdAsync(userId, cancellationToken);
        if (masterId is not int profileId)
        {
            return OfferSubmissionResult.NotApproved;
        }

        var request = await FindAsync(requestId, profileId, userId, cancellationToken);
        if (request is null)
        {
            return OfferSubmissionResult.RequestUnavailable;
        }

        if (request.HasOffer)
        {
            return OfferSubmissionResult.AlreadySubmitted;
        }

        var offer = new ServiceOffer
        {
            ServiceRequestId = requestId,
            MasterProfileId = profileId,
            ProposedPrice = price,
            EstimatedDays = estimatedDays,
            Message = message.Trim()
        };
        db.ServiceOffers.Add(offer);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return OfferSubmissionResult.Created;
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return OfferSubmissionResult.AlreadySubmitted;
        }
    }

    private IQueryable<OfferOpportunity> Opportunities(int masterId, string userId) =>
        db.ServiceRequests
            .Where(request => request.Status == ServiceRequestStatus.Open
                && request.ClientUserId != userId
                && db.MasterServices.Any(service => service.MasterProfileId == masterId
                    && service.ServiceCategoryId == request.ServiceCategoryId))
            .OrderByDescending(request => request.CreatedAtUtc)
            .Select(request => new OfferOpportunity(
                request.Id,
                request.Title,
                request.Description,
                request.City,
                request.ServiceCategory!.Name,
                request.Offers.Any(offer => offer.MasterProfileId == masterId)));
}
