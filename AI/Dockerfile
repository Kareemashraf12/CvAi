FROM python:3.12-slim

ENV PYTHONUNBUFFERED=1 \
    UV_NO_CACHE=0

# Faster dependency resolution/downloads than pip.
COPY --from=ghcr.io/astral-sh/uv:latest /uv /uvx /bin/

# The app loads prompt YAMLs ("src/agents/prompts/...") and uploads
# ("files/...") via paths relative to the working directory, so the
# process must run from the app root.
WORKDIR /app

COPY requirements.txt .

# API-only dependencies: drop Streamlit (used only by the local chat UI in
# src/chatUI) and install markitdown with the [docx] extra, which the .docx
# conversion path requires (keep the version in sync with requirements.txt).
RUN --mount=type=cache,target=/root/.cache/uv \
    grep -v -iE '^(streamlit|markitdown)' requirements.txt > /tmp/requirements-api.txt \
    && echo 'markitdown[docx]==0.1.6' >> /tmp/requirements-api.txt \
    && uv pip install --system --break-system-packages -r /tmp/requirements-api.txt

COPY . .

RUN useradd --create-home appuser \
    && mkdir -p files \
    && chown -R appuser:appuser /app

USER appuser

EXPOSE 8000

HEALTHCHECK --interval=30s --timeout=5s --start-period=40s --retries=3 \
    CMD python -c "import urllib.request; urllib.request.urlopen('http://127.0.0.1:8000/health', timeout=4)" || exit 1

CMD ["uvicorn", "src.main:app", "--host", "0.0.0.0", "--port", "8000"]
