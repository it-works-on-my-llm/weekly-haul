# user.db fixtures

One saved user database per released schema version (`user-v1.db`, `user-v2.db`, ...). `UserSchemaUpgradeTests` copies each one to a temp folder, upgrades the copy to the newest schema, and checks it with `foreign_key_check` and `integrity_check`. The test also checks that the sample rows survive.

## Rules

- Never edit or regenerate a committed fixture. It stands for what real users have on disk.
- Never open a fixture in place; tests work on a copy.

## Making the next one

When a release ships schema version N:

1. With a throwaway test, run `UserDatabase.Upgrade` on a new file, insert sample rows that use every table, then run `PRAGMA journal_mode = DELETE` so the file stands alone with no `-wal`.
2. Save it here as `user-vN.db` and delete the throwaway test.
3. Add its expected row counts to `UserSchemaUpgradeTests`, and list its rows below.

## user-v1.db

Schema version 1. These rows were inserted through a `UserDatabase.Open` connection after `UserDatabase.Upgrade`:

```sql
INSERT INTO item_ref (source, kind, source_id, snap_title, snap_series, snap_number, snap_publisher, snap_key_date, fingerprint, status, created_at)
VALUES ('gcd', 'issue', '125874', 'Daredevil #1', 'Daredevil', '1', 'Marvel', '1964-04', 'daredevil|1|1964', 'ok', '2026-12-03T10:00:00Z');
INSERT INTO item_ref (source, kind, source_id, snap_title, snap_series, snap_number, snap_publisher, snap_key_date, status, missing_since, created_at)
VALUES ('gcd', 'issue', '987654', 'X-Men #1', 'X-Men', '1', 'Marvel', '1963-09', 'missing', '2026-12-03T11:00:00Z', '2026-12-03T10:00:00Z');
INSERT INTO shelf_profile (profile_id, name, based_on, created_at, updated_at)
VALUES (1, 'My shelf', 'story-comics', '2026-12-03T10:00:00Z', '2026-12-03T10:00:00Z');
INSERT INTO shelf_profile_default (profile_id, kind, show) VALUES (1, 'language', 0), (1, 'content_label', 1);
INSERT INTO shelf_profile_choice (profile_id, kind, choice_key, show) VALUES (1, 'language', 'en', 1), (1, 'content_label', 'promo', 0);
INSERT INTO bookmarked_week (week_start, note, created_at) VALUES ('2026-11-30', 'Holiday week', '2026-12-03T10:00:00Z');
INSERT INTO setting (name, value) VALUES ('theme', 'dark');
```
