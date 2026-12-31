"""Create the S3 bucket via a SigV4-signed PUT (MinIO-compatible)."""
import datetime
import hashlib
import hmac
import os
import urllib.error
import urllib.request

access_key = os.environ["MINIO_ACCESS_KEY"]
secret_key = os.environ["MINIO_SECRET_KEY"]
bucket = os.environ.get("S3_BUCKET", "cvai")
region = os.environ.get("AWS_REGION", "us-east-1")
host = "minio:9000"

now = datetime.datetime.now(datetime.timezone.utc)
date = now.strftime("%Y%m%d")
amzdate = now.strftime("%Y%m%dT%H%M%SZ")


def sign(key: bytes, msg: str) -> bytes:
    return hmac.new(key, msg.encode(), hashlib.sha256).digest()


k_date = sign(("AWS4" + secret_key).encode(), date)
k_region = sign(k_date, region)
k_service = sign(k_region, "s3")
k_signing = sign(k_service, "aws4_request")

payload_hash = hashlib.sha256(b"").hexdigest()
signed_headers = "host;x-amz-content-sha256;x-amz-date"
canonical_headers = (
    f"host:{host}\nx-amz-content-sha256:{payload_hash}\nx-amz-date:{amzdate}\n"
)
canonical_request = (
    f"PUT\n/{bucket}\n\n{canonical_headers}\n{signed_headers}\n{payload_hash}"
)
scope = f"{date}/{region}/s3/aws4_request"
string_to_sign = (
    f"AWS4-HMAC-SHA256\n{amzdate}\n{scope}\n"
    f"{hashlib.sha256(canonical_request.encode()).hexdigest()}"
)
signature = hmac.new(k_signing, string_to_sign.encode(), hashlib.sha256).hexdigest()
auth = (
    f"AWS4-HMAC-SHA256 Credential={access_key}/{scope}, "
    f"SignedHeaders={signed_headers}, Signature={signature}"
)

request = urllib.request.Request(
    f"http://{host}/{bucket}",
    method="PUT",
    headers={
        "Authorization": auth,
        "x-amz-date": amzdate,
        "x-amz-content-sha256": payload_hash,
    },
)

try:
    with urllib.request.urlopen(request, timeout=15) as response:
        print(f"bucket create -> {response.status}")
except urllib.error.HTTPError as error:
    body = error.read().decode(errors="replace")[:500]
    print(f"bucket create -> {error.code} {body}")
    if error.code not in (200, 409):
        raise SystemExit(1)
