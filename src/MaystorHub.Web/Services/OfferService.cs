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

public enum OfferAcceptanceResult
{
    Accepted,
    NotFound,
    Unavailable
}

public sealed class OfferService(ApplicationDbContext db)
{
    public Task<int?> FindApprovedMasterIdAsync(string userId, CancellationToken cancellationToken) =>
        db.MasterProfiles
            .Where(profile => profile.UserId == userId && profile.Status == MasterProfileStatus.Approved)
            .Select(profile => (int?)profile.Id)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<List<OfferOpportunity>> ListAsync(int masterId, string userId, CancellationToken cancellationToken) =>
        ToOpportunities(EligibleRequests(masterId, userId).OrderByDescending(request => request.CreatedAtUtc), masterId)
            .ToListAsync(cancellationToken);

    public Task<OfferOpportunity?> FindAsync(int requestId, int masterId, string userId, CancellationToken cancellationToken) =>
        ToOpportunities(EligibleRequests(masterId, userId).Where(request => request.Id == requestId), masterId)
            .SingleOrDefaultAsync(cancellationToken);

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

        var request = await EligibleRequests(profileId, userId)
            .Where(item => item.Id == requestId)
            .Select(item => new
            {
                item.Title,
                item.ClientUserId,
                HasOffer = item.Offers.Any(offer => offer.MasterProfileId == profileId)
            })
            .SingleOrDefaultAsync(cancellationToken);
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
        db.Notifications.Add(new UserNotification
        {
            RecipientUserId = request.ClientUserId,
            Kind = NotificationKind.OfferReceived,
            TargetId = requestId,
            Subject = request.Title
        });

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

    public async Task<OfferAcceptanceResult> AcceptAsync(
        int requestId,
        int offerId,
        string clientUserId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted, cancellationToken);

        var ownedRequest = db.ServiceRequests.Where(request =>
            request.Id == requestId && request.ClientUserId == clientUserId);

        // The conditional update claims the open request for just one acceptance.
        var claimed = await ownedRequest
            .Where(request => request.Status == ServiceRequestStatus.Open
                && request.Offers.Any(offer => offer.Id == offerId && offer.Status == ServiceOfferStatus.Pending))
            .ExecuteUpdateAsync(setters => setters.SetProperty(
                request => request.Status, ServiceRequestStatus.HasAcceptedOffer), cancellationToken);

        if (claimed == 0)
        {
            var belongsToRequest = await ownedRequest
                .AnyAsync(request => request.Offers.Any(offer => offer.Id == offerId), cancellationToken);
            return belongsToRequest ? OfferAcceptanceResult.Unavailable : OfferAcceptanceResult.NotFound;
        }

        var pendingOffers = db.ServiceOffers.Where(offer =>
            offer.ServiceRequestId == requestId && offer.Status == ServiceOfferStatus.Pending);
        var accepted = await pendingOffers
            .Where(offer => offer.Id == offerId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(
                offer => offer.Status, ServiceOfferStatus.Accepted), cancellationToken);

        if (accepted == 0)
        {
            return OfferAcceptanceResult.Unavailable;
        }

        var agreedPrice = await db.ServiceOffers
            .Where(offer => offer.Id == offerId)
            .Select(offer => offer.ProposedPrice)
            .SingleAsync(cancellationToken);

        await pendingOffers.ExecuteUpdateAsync(setters => setters.SetProperty(
            offer => offer.Status, ServiceOfferStatus.Rejected), cancellationToken);

        db.WorkOrders.Add(new WorkOrder
        {
            ServiceRequestId = requestId,
            ServiceOfferId = offerId,
            AgreedPrice = agreedPrice
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return OfferAcceptanceResult.Accepted;
    }

    private IQueryable<ServiceRequest> EligibleRequests(int masterId, string userId) =>
        db.ServiceRequests
            .Where(request => request.Status == ServiceRequestStatus.Open
                && request.ClientUserId != userId
                && db.MasterServices.Any(service => service.MasterProfileId == masterId
                    && service.ServiceCategoryId == request.ServiceCategoryId));

    private static IQueryable<OfferOpportunity> ToOpportunities(IQueryable<ServiceRequest> requests, int masterId) =>
        requests.Select(request => new OfferOpportunity(
            request.Id,
            request.Title,
            request.Description,
            request.City,
            request.ServiceCategory!.Name,
            request.Offers.Any(offer => offer.MasterProfileId == masterId)));
}
