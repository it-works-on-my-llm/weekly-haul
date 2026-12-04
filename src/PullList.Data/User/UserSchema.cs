namespace PullList.Data;

/// <summary>The user database's schema: the migrations that build user.db, in order.</summary>
/// <remarks>
/// <para>
/// Shipped migrations are never edited; a change is a new migration. A test
/// pins each shipped migration's SQL by checksum.
/// </para>
/// <para>
/// Every user table that refers to releases data goes through item_ref, with
/// ON DELETE RESTRICT. None do in v1; read tracking will be the first. A saved
/// reference is keyed by (source, kind, source_id), never a releases.db row
/// id, and keeps a snapshot for display when the item can't be found.
/// </para>
/// <para>
/// Shelf profiles: a kind with no default row shows everything of that kind;
/// a choice row overrides the default for its key. Keys are the stable ids
/// from the label rules and publisher configs. Presets live in the app, not
/// here; based_on names the preset a profile was copied from.
/// </para>
/// <para>
/// Bookmarked weeks are keyed by the shop week's Monday (yyyy-MM-dd); the
/// CHECK refuses impossible dates and days that aren't Mondays. Timestamps are
/// UTC, written by the app as yyyy-MM-ddTHH:mm:ssZ.
/// </para>
/// </remarks>
public static class UserSchema
{
    private static readonly Migration V1 = new(1, "schema v1", Sql.Of($"""
        CREATE TABLE item_ref (
          ref_id          INTEGER PRIMARY KEY AUTOINCREMENT,
          source          TEXT NOT NULL CHECK (length(source) BETWEEN 1 AND 64),
          kind            TEXT NOT NULL CHECK (kind IN ('issue','series','publisher','imprint','edition')),
          source_id       TEXT NOT NULL CHECK (length(source_id) BETWEEN 1 AND 256),
          snap_title      TEXT NOT NULL,
          snap_series     TEXT,
          snap_number     TEXT,
          snap_publisher  TEXT,
          snap_key_date   TEXT CHECK (snap_key_date IS NULL
                            OR snap_key_date GLOB '[0-9][0-9][0-9][0-9]'
                            OR snap_key_date GLOB '[0-9][0-9][0-9][0-9]-[0-9][0-9]'
                            OR snap_key_date GLOB '[0-9][0-9][0-9][0-9]-[0-9][0-9]-[0-9][0-9]'),
          fingerprint     TEXT,
          status          TEXT NOT NULL DEFAULT 'ok' CHECK (status IN ('ok','redirected','missing','user')),
          redirected_from TEXT,
          last_seen_build TEXT,
          missing_since   TEXT CHECK (missing_since IS NULL OR missing_since GLOB '[0-9][0-9][0-9][0-9]-[0-9][0-9]-[0-9][0-9]T[0-9][0-9]:[0-9][0-9]:[0-9][0-9]Z'),
          created_at      TEXT NOT NULL CHECK (created_at GLOB '[0-9][0-9][0-9][0-9]-[0-9][0-9]-[0-9][0-9]T[0-9][0-9]:[0-9][0-9]:[0-9][0-9]Z'),
          UNIQUE (source, kind, source_id)
        ) STRICT;
        CREATE INDEX item_ref_fingerprint ON item_ref(fingerprint) WHERE fingerprint IS NOT NULL;
        CREATE INDEX item_ref_problem ON item_ref(status) WHERE status <> 'ok';

        CREATE TABLE shelf_profile (
          profile_id INTEGER PRIMARY KEY,
          name       TEXT NOT NULL UNIQUE CHECK (length(trim(name)) > 0),
          based_on   TEXT,
          created_at TEXT NOT NULL CHECK (created_at GLOB '[0-9][0-9][0-9][0-9]-[0-9][0-9]-[0-9][0-9]T[0-9][0-9]:[0-9][0-9]:[0-9][0-9]Z'),
          updated_at TEXT NOT NULL CHECK (updated_at GLOB '[0-9][0-9][0-9][0-9]-[0-9][0-9]-[0-9][0-9]T[0-9][0-9]:[0-9][0-9]:[0-9][0-9]Z')
        ) STRICT;

        CREATE TABLE shelf_profile_default (
          profile_id INTEGER NOT NULL REFERENCES shelf_profile(profile_id) ON DELETE CASCADE,
          kind       TEXT NOT NULL CHECK (kind IN ('language','format','content_label','imprint','publisher')),
          show       INTEGER NOT NULL CHECK (show IN (0,1)),
          PRIMARY KEY (profile_id, kind)
        ) STRICT, WITHOUT ROWID;

        CREATE TABLE shelf_profile_choice (
          profile_id INTEGER NOT NULL REFERENCES shelf_profile(profile_id) ON DELETE CASCADE,
          kind       TEXT NOT NULL CHECK (kind IN ('language','format','content_label','imprint','publisher')),
          choice_key TEXT NOT NULL CHECK (length(choice_key) BETWEEN 1 AND 128),
          show       INTEGER NOT NULL CHECK (show IN (0,1)),
          PRIMARY KEY (profile_id, kind, choice_key)
        ) STRICT, WITHOUT ROWID;

        CREATE TABLE bookmarked_week (
          week_start TEXT PRIMARY KEY CHECK (date(week_start) IS week_start AND strftime('%w', week_start) = '1'),
          note       TEXT,
          created_at TEXT NOT NULL CHECK (created_at GLOB '[0-9][0-9][0-9][0-9]-[0-9][0-9]-[0-9][0-9]T[0-9][0-9]:[0-9][0-9]:[0-9][0-9]Z')
        ) STRICT, WITHOUT ROWID;

        CREATE TABLE setting (
          name  TEXT PRIMARY KEY CHECK (length(name) BETWEEN 1 AND 128),
          value TEXT NOT NULL
        ) STRICT, WITHOUT ROWID;
        """));

    /// <summary>Every user.db migration, numbered 1, 2, 3, ...</summary>
    public static IReadOnlyList<Migration> Migrations { get; } = [V1];
}
