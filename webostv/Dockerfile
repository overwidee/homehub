FROM python:3.12-slim

ENV PYTHONDONTWRITEBYTECODE=1 \
    PYTHONUNBUFFERED=1 \
    WEBOSTV_DATA_DIR=/data

WORKDIR /app

COPY requirements.txt ./
# Зависимости заранее скачаны под linux/x86_64/py3.12 и лежат в ./wheels: сборка не обращается к PyPI.
COPY wheels /wheels
RUN pip install --no-cache-dir --no-index --find-links=/wheels -r requirements.txt

COPY app.py ./
RUN mkdir -p /data
VOLUME ["/data"]
EXPOSE 8000

CMD ["uvicorn", "app:app", "--host", "0.0.0.0", "--port", "8000", "--log-level", "warning"]
