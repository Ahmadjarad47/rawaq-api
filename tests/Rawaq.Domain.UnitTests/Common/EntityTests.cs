using Rawaq.Domain.Common;

namespace Rawaq.Domain.UnitTests.Common;

public sealed class EntityTests
{
    private sealed class Sample : AuditableEntity;

    [Fact]
    public void Ids_are_time_ordered_version_7_guids()
    {
        var a = new Sample();
        var b = new Sample();

        Assert.Equal(7, a.Id.Version);
        Assert.NotEqual(a.Id, b.Id);
    }

    [Fact]
    public void A_version_matches_only_itself()
    {
        var entity = new Sample();

        Assert.True(entity.HasVersion(0));
        Assert.False(entity.HasVersion(1));
    }

    [Fact]
    public void Audit_stamps_record_who_and_when()
    {
        var entity = new Sample();
        var at = DateTimeOffset.UtcNow;
        var user = Guid.NewGuid();

        entity.SetCreated(at, user);
        entity.SetUpdated(at.AddMinutes(1), user);

        Assert.Equal(at, entity.CreatedAt);
        Assert.Equal(user, entity.CreatedBy);
        Assert.Equal(at.AddMinutes(1), entity.UpdatedAt);
    }
}
