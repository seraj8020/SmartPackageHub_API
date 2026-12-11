"""Verify PackageHubRevamp has only platform.admin after wipe+seed.

Usage: python scripts/_verify_users.py "host=... dbname=PackageHubRevamp ..."  (or set SPH_DB_DSN)
"""
import os
import sys

import psycopg2

dsn = sys.argv[1] if len(sys.argv) > 1 else os.environ.get("SPH_DB_DSN", "")
if not dsn:
    raise SystemExit("Pass the connection string as an argument or set SPH_DB_DSN.")

c = psycopg2.connect(dsn)
cur = c.cursor()
cur.execute("SELECT current_database()")
db = cur.fetchone()[0]
assert db == "PackageHubRevamp", db

cur.execute(
    'SELECT "Id", "Username", "Status", '
    '("PasswordHash" IS NOT NULL AND "PasswordHash" <> \'\') AS has_pwd '
    'FROM "Users" ORDER BY "Username"'
)
rows = cur.fetchall()
print("users:", rows)

cur.execute('SELECT COUNT(*) FROM "Users"')
print("user_count:", cur.fetchone()[0])
cur.execute('SELECT COUNT(*) FROM "Societies"')
print("societies:", cur.fetchone()[0])
c.close()
