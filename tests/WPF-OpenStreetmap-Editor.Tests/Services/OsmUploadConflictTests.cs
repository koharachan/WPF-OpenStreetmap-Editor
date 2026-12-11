using System.Net;
using WPF_OpenStreetmap_Editor.Services;

namespace WPF_OpenStreetmap_Editor.Tests.Services;

public class OsmUploadConflictTests {
    [Fact]
    public void TryParse_ReadsVersionMismatch() {
        var conflict = OsmUploadConflict.TryParse(
            HttpStatusCode.Conflict,
            "Version mismatch: Provided 2, server had: 3 of Node 4507");

        Assert.Equal(
            new OsmUploadConflict(OsmUploadConflictKind.VersionMismatch, "node", 4507, LocalVersion: 2, ServerVersion: 3),
            conflict);
    }

    [Fact]
    public void TryParse_ReadsClosedChangeset() {
        var conflict = OsmUploadConflict.TryParse(
            HttpStatusCode.Conflict,
            "The changeset 123 was closed at 2026-12-01 10:00:00 UTC");

        Assert.Equal(OsmUploadConflictKind.ChangesetClosed, conflict?.Kind);
        Assert.Equal(123, conflict?.PrimitiveId);
    }

    [Fact]
    public void TryParse_ReadsPreconditionStillInUse() {
        var conflict = OsmUploadConflict.TryParse(
            HttpStatusCode.PreconditionFailed,
            "Precondition failed: Node 5 is still used by ways 7,8.");

        Assert.Equal(OsmUploadConflictKind.StillInUse, conflict?.Kind);
        Assert.Equal("node", conflict?.PrimitiveType);
        Assert.Equal(5, conflict?.PrimitiveId);
        Assert.Equal("ways 7,8", conflict?.Detail);
    }

    [Fact]
    public void TryParse_ReadsPreconditionMissingReferences() {
        var conflict = OsmUploadConflict.TryParse(
            HttpStatusCode.PreconditionFailed,
            "Precondition failed: Way 12 requires the nodes with id in (3,4), which either do not exist, or are not visible.");

        Assert.Equal(OsmUploadConflictKind.MissingReferences, conflict?.Kind);
        Assert.Equal("way", conflict?.PrimitiveType);
        Assert.Equal(12, conflict?.PrimitiveId);
        Assert.Equal("nodes with id in (3,4)", conflict?.Detail);
    }

    [Fact]
    public void TryParse_ReadsAlreadyDeleted() {
        var conflict = OsmUploadConflict.TryParse(
            HttpStatusCode.Gone,
            "The node with the id 99 has already been deleted");

        Assert.Equal(new OsmUploadConflict(OsmUploadConflictKind.AlreadyDeleted, "node", 99), conflict);
    }

    [Fact]
    public void TryParse_FallsBackToGenericForUnknownConflictBody() {
        var conflict = OsmUploadConflict.TryParse(HttpStatusCode.Conflict, "Something unexpected");

        Assert.Equal(OsmUploadConflictKind.Generic, conflict?.Kind);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.RequestEntityTooLarge)]
    public void TryParse_IgnoresNonConflictStatuses(HttpStatusCode statusCode) {
        Assert.Null(OsmUploadConflict.TryParse(statusCode, "Version mismatch: Provided 2, server had: 3 of Node 1"));
    }
}
