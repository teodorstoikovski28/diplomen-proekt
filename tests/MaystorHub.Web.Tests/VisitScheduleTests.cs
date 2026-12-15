using MaystorHub.Web.Models;
using Xunit;

namespace MaystorHub.Web.Tests;

public sealed class VisitScheduleTests
{
    private static readonly DateTime NowUtc = new(2026, 12, 15, 11, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(false, 1, true)]
    [InlineData(true, 1, false)]
    [InlineData(false, -1, false)]
    public void OnlyClientCanConfirmAFutureProposal(bool isMaster, int hoursFromNow, bool canConfirm)
    {
        var actions = VisitSchedule.AvailableActions(
            WorkOrderStatus.Confirmed, VisitStatus.Proposed, isMaster, NowUtc.AddHours(hoursFromNow), NowUtc);

        Assert.Equal(canConfirm, actions.Contains(VisitStatus.Confirmed));
        Assert.Contains(VisitStatus.Cancelled, actions);
    }

    [Theory]
    [InlineData(false, -1, false)]
    [InlineData(true, 1, false)]
    [InlineData(true, -1, true)]
    public void OnlyMasterCanRecordProgressAfterTheStart(bool isMaster, int hoursFromNow, bool canUpdate)
    {
        var actions = VisitSchedule.AvailableActions(
            WorkOrderStatus.InProgress, VisitStatus.Confirmed, isMaster, NowUtc.AddHours(hoursFromNow), NowUtc);

        Assert.Equal(canUpdate, actions.Contains(VisitStatus.Completed));
        Assert.Equal(canUpdate, actions.Contains(VisitStatus.Delayed));
    }

    [Theory]
    [InlineData(WorkOrderStatus.Confirmed, VisitStatus.Cancelled)]
    [InlineData(WorkOrderStatus.Confirmed, VisitStatus.Completed)]
    [InlineData(WorkOrderStatus.Cancelled, VisitStatus.Proposed)]
    public void ClosedVisitsOrOrdersHaveNoActions(WorkOrderStatus order, VisitStatus visit)
    {
        Assert.Empty(VisitSchedule.AvailableActions(order, visit, false, NowUtc.AddHours(1), NowUtc));
    }

    [Theory]
    [InlineData(3, 28)]
    [InlineData(10, 31)]
    public void RejectsTimesDuringTheSofiaClockTransition(int month, int day)
    {
        Assert.Null(SofiaTime.ToUtc(new DateTime(2027, month, day, 3, 30, 0)));
    }

    [Fact]
    public void RoundTripsANormalSofiaAppointment()
    {
        var local = new DateTime(2026, 12, 18, 14, 30, 0);
        var utc = Assert.IsType<DateTime>(SofiaTime.ToUtc(local));

        Assert.Equal(new DateTime(2026, 12, 18, 12, 30, 0, DateTimeKind.Utc), utc);
        Assert.Equal(local, SofiaTime.ToLocal(utc));
    }
}
