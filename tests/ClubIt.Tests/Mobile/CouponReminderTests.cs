using ClubIt.Mobile.Core.Services;

namespace ClubIt.Tests.Mobile;

public class CouponReminderTests
{
    private static readonly CouponExpiry Coupon = new("a", "שופרסל", new DateOnly(2027, 1, 20));
    private static readonly HashSet<string> None = [];

    private static DateTime At(int day, int hour) => new(2027, 1, day, hour, 0, 0);

    [Theory]
    [InlineData(12, 12, 0)] // 8 days left
    [InlineData(13, 9, 0)]  // the week starts, but it is before 10:00
    [InlineData(13, 10, 1)]
    [InlineData(18, 12, 1)] // late (the phone was off), still once
    [InlineData(19, 12, 1)]
    [InlineData(20, 12, 1)]
    [InlineData(20, 22, 0)] // not at night
    [InlineData(21, 12, 0)] // expired
    public void Due_by_date_and_hour(int day, int hour, int count) =>
        Assert.Equal(count, CouponReminderPlan.Due([Coupon], At(day, hour), None).Count);

    [Fact]
    public void Each_stage_is_shown_once_and_the_next_one_is_scheduled()
    {
        var shown = new HashSet<string>();
        Assert.Equal(At(13, 10), CouponReminderPlan.Next([Coupon], At(1, 12), shown));

        var week = Assert.Single(CouponReminderPlan.Due([Coupon], At(13, 10), shown));
        Assert.Contains("בעוד 7 ימים", week.Title);
        shown.Add(week.Key);
        Assert.Empty(CouponReminderPlan.Due([Coupon], At(14, 10), shown));
        Assert.Equal(At(19, 10), CouponReminderPlan.Next([Coupon], At(13, 10), shown));

        var last = Assert.Single(CouponReminderPlan.Due([Coupon], At(19, 10), shown));
        Assert.Contains("מחר", last.Title);
        shown.Add(last.Key);
        Assert.Null(CouponReminderPlan.Next([Coupon], At(19, 10), shown));
    }

    [Fact]
    public void A_new_date_on_the_same_coupon_reminds_again()
    {
        var shown = CouponReminderPlan.Due([Coupon], At(19, 10), None).Select(r => r.Key).ToHashSet();
        var renewed = Coupon with { Expires = new DateOnly(2027, 1, 26) };
        Assert.Single(CouponReminderPlan.Due([renewed], At(19, 10), shown));
    }

    [Fact]
    public void Something_due_at_night_waits_for_the_morning_and_is_dropped_if_too_late()
    {
        Assert.Equal(At(20, 10), CouponReminderPlan.Next([Coupon], At(19, 23), None));
        Assert.Null(CouponReminderPlan.Next([Coupon], At(20, 23), None));
    }

    [Fact]
    public void Parse_skips_what_is_not_a_dated_coupon()
    {
        var list = CouponReminderPlan.Parse(
            """[{"id":"a","name":"x","exp":"2027-01-20"},{"id":"b","name":"y","exp":""},{"name":"z","exp":"2027-01-20"},{"id":5},7]""");
        Assert.Equal("a", Assert.Single(list).Id);
        Assert.Empty(CouponReminderPlan.Parse("not json"));
        Assert.Empty(CouponReminderPlan.Parse("{}"));
    }
}
