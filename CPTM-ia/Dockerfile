# A IA dos dormentes (Python) num container só dela: o código da IA como veio (src/), os dois modelos e a porta HTTP
# (servidor.py). Só o back a alcança (http://ia:8045); ela não toca no banco.
# Decisão: IA dos dormentes em Python, num container à parte (Victor, 2026-12-03).
FROM python:3.13-slim

# O OpenCV do pip precisa destas bibliotecas do Linux; o curl é do healthcheck (GET /hc).
RUN apt-get update \
 && apt-get install -y --no-install-recommends libgl1 libglib2.0-0 curl \
 && rm -rf /var/lib/apt/lists/*

WORKDIR /app
# As bibliotecas antes do código: mudar o código não baixa o torch de novo.
COPY requirements-docker.txt .
RUN pip install --no-cache-dir -r requirements-docker.txt

COPY src/ src/
COPY modelos/ modelos/
COPY servidor.py .

# Hora de Brasília, como o back; o log sai na hora (sem buffer).
ENV TZ=America/Sao_Paulo \
    PYTHONUNBUFFERED=1
EXPOSE 8045
CMD ["uvicorn", "servidor:app", "--host", "0.0.0.0", "--port", "8045"]
