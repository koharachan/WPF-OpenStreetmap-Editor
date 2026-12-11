using System.Net;
using System.Text.RegularExpressions;

namespace WPF_OpenStreetmap_Editor.Services;

public enum OsmUploadConflictKind {
    Generic,
    VersionMismatch,
    ChangesetClosed,
    StillInUse,
    MissingReferences,
    AlreadyDeleted
}

/// <summary>
/// A data conflict reported by the OSM API while uploading (HTTP 409, 410 or 412), parsed from
/// the plain-text error body so the user can be told which object clashed and what to do.
/// </summary>
public sealed record OsmUploadConflict(
    OsmUploadConflictKind Kind,
    string? PrimitiveType = null,
    long? PrimitiveId = null,
    string? Detail = null,
    long? LocalVersion = null,
    long? ServerVersion = null) {
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(200);

    // Formats follow the error strings of the openstreetmap-website API (api/0.6).
    private static readonly Regex VersionMismatch = new(
        @"Version mismatch: Provided (?<local>\d+), server had: (?<server>\d+) of (?<type>Node|Way|Relation) (?<id>-?\d+)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeout);
    private static readonly Regex ChangesetClosed = new(
        @"The changeset (?<id>\d+) was closed",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeout);
    private static readonly Regex StillInUse = new(
        @"(?<type>Node|Way|Relation) (?<id>-?\d+) is still used by (?<detail>(?:nodes|ways|relations) [\d,\s]+)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeout);
    private static readonly Regex MissingReferences = new(
        @"(?<type>Node|Way|Relation)(?: with id)? (?<id>-?\d+) requires the (?<detail>(?:nodes|ways|relations) with id in \([\d,\s]+\))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeout);
    private static readonly Regex AlreadyDeleted = new(
        @"The (?<type>node|way|relation) with the id (?<id>-?\d+) has already been deleted",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeout);

    public static OsmUploadConflict? TryParse(HttpStatusCode statusCode, string? responseBody) {
        if (statusCode is not (HttpStatusCode.Conflict or HttpStatusCode.Gone or HttpStatusCode.PreconditionFailed)) {
            return null;
        }

        var body = responseBody ?? "";
        try {
            if (VersionMismatch.Match(body) is { Success: true } version) {
                return new OsmUploadConflict(
                    OsmUploadConflictKind.VersionMismatch,
                    NormalizeType(version),
                    ParseId(version),
                    LocalVersion: long.Parse(version.Groups["local"].Value),
                    ServerVersion: long.Parse(version.Groups["server"].Value));
            }
            if (ChangesetClosed.Match(body) is { Success: true } closed) {
                return new OsmUploadConflict(OsmUploadConflictKind.ChangesetClosed, "changeset", long.Parse(closed.Groups["id"].Value));
            }
            if (StillInUse.Match(body) is { Success: true } inUse) {
                return new OsmUploadConflict(OsmUploadConflictKind.StillInUse, NormalizeType(inUse), ParseId(inUse), inUse.Groups["detail"].Value.Trim().TrimEnd('.', ','));
            }
            if (MissingReferences.Match(body) is { Success: true } missing) {
                return new OsmUploadConflict(OsmUploadConflictKind.MissingReferences, NormalizeType(missing), ParseId(missing), missing.Groups["detail"].Value.Trim());
            }
            if (AlreadyDeleted.Match(body) is { Success: true } deleted) {
                return new OsmUploadConflict(OsmUploadConflictKind.AlreadyDeleted, NormalizeType(deleted), ParseId(deleted));
            }
        } catch (RegexMatchTimeoutException) {
            // Fall through to the generic conflict message for pathological bodies.
        }

        return new OsmUploadConflict(OsmUploadConflictKind.Generic);
    }

    public string Describe(LocalizationService localization) {
        ArgumentNullException.ThrowIfNull(localization);
        return Kind switch {
            OsmUploadConflictKind.VersionMismatch => localization.Format(
                "Main.OsmUpload.Conflict.VersionMismatch", PrimitiveType, PrimitiveId, LocalVersion, ServerVersion),
            OsmUploadConflictKind.ChangesetClosed => localization.Format("Main.OsmUpload.Conflict.ChangesetClosed", PrimitiveId),
            OsmUploadConflictKind.StillInUse => localization.Format(
                "Main.OsmUpload.Conflict.StillInUse", PrimitiveType, PrimitiveId, Detail),
            OsmUploadConflictKind.MissingReferences => localization.Format(
                "Main.OsmUpload.Conflict.MissingReferences", PrimitiveType, PrimitiveId, Detail),
            OsmUploadConflictKind.AlreadyDeleted => localization.Format(
                "Main.OsmUpload.Conflict.AlreadyDeleted", PrimitiveType, PrimitiveId),
            _ => localization.GetString("Main.OsmUpload.Conflict.Generic")
        };
    }

    private static string NormalizeType(Match match) => match.Groups["type"].Value.ToLowerInvariant();

    private static long ParseId(Match match) => long.Parse(match.Groups["id"].Value);
}
