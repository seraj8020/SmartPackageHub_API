"""Truncate all app tables on PackageHubRevamp only, keep __EFMigrationsHistory.

Same approach used previously for QA wipe/reseed:
1) TRUNCATE all public tables except migrations
2) Run API: dotnet run -- --seed-only  (platform.admin from Users.json)

Usage (connection string is required; never hard-code credentials here):
  python scripts/wipe_and_reseed_qa.py "host=... dbname=PackageHubRevamp user=... password=..."
  SPH_DB_DSN="host=... dbname=PackageHubRevamp ..." python scripts/wipe_and_reseed_qa.py
"""
from __future__ import annotations

import os
import sys

import psycopg2

EXPECTED_DB = "PackageHubRevamp"

CONN = sys.argv[1] if len(sys.argv) > 1 else os.environ.get("SPH_DB_DSN", "")
if not CONN:
    raise SystemExit("Pass the connection string as an argument or set SPH_DB_DSN.")


def main() -> None:
    conn = psycopg2.connect(CONN)
    conn.autocommit = False
    cur = conn.cursor()

    cur.execute("SELECT current_database(), current_user")
    db, user = cur.fetchone()
    print(f"connected db={db} user={user}")
    if db != EXPECTED_DB:
        raise SystemExit(f"Refusing to wipe database '{db}'. Expected '{EXPECTED_DB}'.")

    cur.execute(
        """
        SELECT tablename
        FROM pg_tables
        WHERE schemaname = 'public'
          AND tablename <> '__EFMigrationsHistory'
        ORDER BY tablename
        """
    )
    tables = [r[0] for r in cur.fetchall()]
    if not tables:
        raise SystemExit("No public tables found to truncate.")

    quoted = ", ".join(f'"{t}"' for t in tables)
    print("Truncating:")
    for t in tables:
        print(f"  - {t}")

    cur.execute(f"TRUNCATE TABLE {quoted} RESTART IDENTITY CASCADE")
    conn.commit()
    print("TRUNCATE committed.")

    # Verify emptiness + migrations preserved
    cur.execute(
        """
        SELECT COUNT(*) FROM information_schema.tables
        WHERE table_schema = 'public' AND table_name = '__EFMigrationsHistory'
        """
    )
    if cur.fetchone()[0] != 1:
        raise SystemExit("__EFMigrationsHistory missing after wipe — abort.")

    nonempty = []
    for t in tables:
        cur.execute(f'SELECT COUNT(*) FROM "{t}"')
        n = cur.fetchone()[0]
        if n:
            nonempty.append((t, n))
    if nonempty:
        raise SystemExit(f"Tables still have rows after wipe: {nonempty}")

    print("All app tables empty. Migrations kept.")
    print("Next: run API with --seed-only to insert platform.admin")
    cur.close()
    conn.close()


if __name__ == "__main__":
    main()
