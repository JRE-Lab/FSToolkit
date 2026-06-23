"""
Simulates the FSToolkit.Next audit hash chain logic in Python and asserts it behaves correctly.
This is a sandbox-runnable correctness check for the C# AuditLogger's hash algorithm.

If the C# implementation and this simulator disagree on the hash of a given row,
one of them has a bug. This exercises:
  - Canonical row serialization (pipe-joined fields)
  - SHA-256 hashing
  - Hash-chain linking (prev_hash | row data -> row_hash)
  - Tamper detection: altering any field or row order breaks verification.

Mirrors AuditLogger.ComputeRowHash and VerifyChainAsync.
"""
import hashlib


def compute_row_hash(prev_hash: str, entry: dict, parms_json: str | None) -> str:
    """Match AuditLogger.ComputeRowHash canonical form exactly."""
    canonical = "|".join([
        prev_hash,
        entry["timestamp_utc"],
        entry["operator"],
        entry["invocation_id"],
        entry["action_id"],
        entry.get("target_computer", "") or "",
        entry.get("target_user", "") or "",
        parms_json or "",
        entry["status"],
        entry.get("summary", "") or "",
        str(entry["duration_ms"]),
        "1" if entry.get("is_sensitive") else "0",
        entry.get("error_message", "") or "",
    ])
    return hashlib.sha256(canonical.encode("utf-8")).hexdigest().upper()


def verify_chain(rows: list[dict]) -> tuple[bool, str | None]:
    prev = ""
    for i, row in enumerate(rows):
        stored_prev = row["prev_hash"]
        stored_hash = row["row_hash"]
        parms_json = row.get("parameters_json")

        if stored_prev != prev:
            return False, f"Broken chain at row {i + 1}: prev_hash mismatch"

        computed = compute_row_hash(prev, row, parms_json)
        if computed != stored_hash:
            return False, f"Tampering detected at row {i + 1}"
        prev = stored_hash
    return True, None


def sign_row(prev: str, entry: dict, parms_json: str | None) -> dict:
    row_hash = compute_row_hash(prev, entry, parms_json)
    return {**entry, "parameters_json": parms_json, "prev_hash": prev, "row_hash": row_hash}


def make_entry(action_id: str, **kwargs) -> dict:
    return {
        "timestamp_utc": "2026-04-23T15:00:00Z",
        "operator": "testop",
        "invocation_id": f"inv-{action_id}",
        "action_id": action_id,
        "target_computer": "WKS-001",
        "target_user": None,
        "status": "Success",
        "summary": "ok",
        "duration_ms": 100,
        "is_sensitive": False,
        "error_message": None,
        **kwargs,
    }


def build_chain(n: int) -> list[dict]:
    chain = []
    prev = ""
    for i in range(n):
        e = make_entry(f"test.{i}")
        signed = sign_row(prev, e, None)
        prev = signed["row_hash"]
        chain.append(signed)
    return chain


def main():
    # 1. Empty chain verifies
    ok, reason = verify_chain([])
    assert ok, f"empty chain should verify: {reason}"
    print("PASS: empty chain verifies")

    # 2. Single entry
    ok, reason = verify_chain(build_chain(1))
    assert ok, f"single entry: {reason}"
    print("PASS: single entry round-trips")

    # 3. Ten entries
    ok, reason = verify_chain(build_chain(10))
    assert ok, f"ten entries: {reason}"
    print("PASS: 10-entry chain verifies")

    # 4. Tampered summary detected
    chain = build_chain(5)
    chain[2]["summary"] = "TAMPERED"
    ok, reason = verify_chain(chain)
    assert not ok and "Tampering" in reason, f"expected tampering detection, got {reason}"
    print(f"PASS: tampering detected ({reason})")

    # 5. Deleted row detected (break chain link)
    chain = build_chain(5)
    del chain[2]
    ok, reason = verify_chain(chain)
    assert not ok, "expected broken chain after deletion"
    print(f"PASS: row deletion breaks chain ({reason})")

    # 6. Reordering detected
    chain = build_chain(5)
    chain[1], chain[2] = chain[2], chain[1]
    ok, reason = verify_chain(chain)
    assert not ok, "expected broken chain after reorder"
    print(f"PASS: reordering breaks chain ({reason})")

    # 7. Sensitive flag persists & affects hash
    e1 = make_entry("laps.reveal", is_sensitive=False)
    e2 = make_entry("laps.reveal", is_sensitive=True)
    h1 = compute_row_hash("", e1, None)
    h2 = compute_row_hash("", e2, None)
    assert h1 != h2, "sensitive flag must alter hash"
    print("PASS: sensitive flag influences hash")

    # 8. Determinism: same inputs → same hash
    h_a = compute_row_hash("prev", make_entry("x"), '{"k":"v"}')
    h_b = compute_row_hash("prev", make_entry("x"), '{"k":"v"}')
    assert h_a == h_b, "hash should be deterministic"
    print("PASS: hash is deterministic")

    print("\nAll 8 hash-chain invariants hold.")
    print("The C# AuditLogger implementation must produce identical hashes for identical inputs.")


if __name__ == "__main__":
    main()
