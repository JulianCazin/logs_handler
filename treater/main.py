import os
import json
import httpx
import hashlib
import csv
import codecs
from fastapi import FastAPI, HTTPException, UploadFile, File

app = FastAPI()

BACKEND_URL = os.getenv("BACKEND_URL", "http://backend:8001")


async def call_api(
    client: httpx.AsyncClient,
    url: str,
    method: str,
    payload: list = None,
    params: dict = None,
):
    try:
        if method == "get":
            response = await client.get(url=url, params=params)
        elif method == "post":
            response = await client.post(url=url, json=payload)
        else:
            raise ValueError(f"{method} is not recognized. Please use get or post.")

        response.raise_for_status()
        return response.json()
    except httpx.HTTPError as e:
        print(f"Erreur API: {e}")
        raise HTTPException(
            status_code=500, detail="Error while communicating with our servers."
        )


def generate_log_hash(data: dict) -> str:
    encoded_data = json.dumps(data, sort_keys=True).encode()
    return hashlib.sha256(encoded_data).hexdigest()


def get_payload(obj, hash):
    raw_date = obj.get("Migration start time", "")
    clean_date = raw_date.split(" (")[0] if " (" in raw_date else raw_date
    iso_date = clean_date.replace(" ", "T")
    return {
        "migration_start_time": iso_date,
        "sub_job_id": obj.get("Sub job ID"),
        "title": obj.get("Title"),
        "item_type": obj.get("Type"),
        "source_id": obj.get("Source ID"),
        "source_path": obj.get("Source"),
        "destination_id": obj.get("Destination ID"),
        "destination_url": obj.get("Destination"),
        "item_size": obj.get("Size"),
        "status": obj.get("Status"),
        "migration_action": obj.get("Migration action"),
        "comment": obj.get("Comment"),
        "error_code": obj.get("Error code"),
        "log_hash": hash,
    }


@app.post("/upload-logs")
async def upload_logs(file: UploadFile = File(...)):
    csv_reader = csv.DictReader(codecs.iterdecode(file.file, "utf-8-sig"))

    rows_by_date = {}
    for row in csv_reader:
        try:
            date_key = row.get("Migration start time", "").split(" ")[0]
            if not date_key:
                continue

            if date_key not in rows_by_date:
                rows_by_date[date_key] = []
            rows_by_date[date_key].append(row)
        except Exception:
            continue

    total_inserted = 0
    total_skipped = 0

    async with httpx.AsyncClient() as client:
        for date_key, rows in rows_by_date.items():
            existing_hashes_resp = await call_api(
                client,
                f"{BACKEND_URL}/logs/hashes",
                method="get",
                params={"date": date_key},
            )

            existing_hashes = set(existing_hashes_resp)

            batch_to_send = []
            for row in rows:
                h = generate_log_hash(row)
                print(f"hash: {h}")

                if h not in existing_hashes:
                    batch_to_send.append(get_payload(row, h))
                    total_inserted += 1
                else:
                    total_skipped += 1

                if len(batch_to_send) >= 500:
                    await call_api(
                        client,
                        f"{BACKEND_URL}/store-bulk",
                        method="post",
                        payload=batch_to_send,
                    )
                    print("Bulk posted")
                    batch_to_send = []

            if batch_to_send:
                await call_api(
                    client,
                    f"{BACKEND_URL}/store-bulk",
                    method="post",
                    payload=batch_to_send,
                )

    return {
        "status": "success",
        "inserted": total_inserted,
        "skipped_duplicates": total_skipped,
    }


@app.get("/logs")
async def get_logs(search: str = None):
    async with httpx.AsyncClient() as client:
        data = await call_api(
            client, f"{BACKEND_URL}/logs", method="get", params={"search": search}
        )
        return {"status": "success", "data": data}
