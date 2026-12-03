"""Porta HTTP da IA dos dormentes: recebe a foto da nossa API (C#), roda o código da IA como ele veio e devolve o
resultado em JSON, com o mesmo número de pedido. Não toca no banco e não guarda nada (decisão: IA dos dormentes em
Python, num container à parte, 2026-12-03). GET /hc diz se os modelos carregaram (padrão do Victor: porta 8045 e /hc).

Rodar: uvicorn servidor:app --host 0.0.0.0 --port 8045
"""
import hashlib
import sys
import tempfile
import threading
from pathlib import Path

import joblib
from fastapi import FastAPI, File, Form, UploadFile
from fastapi.responses import JSONResponse

# O código da IA fica em src/, como veio do ML-dormentes: só importamos as funções dele, sem mudar nada.
sys.path.insert(0, str(Path(__file__).resolve().parent / "src"))
from comum import RAIZ, VERSAO, caracteristicas, decidir  # noqa: E402
from recortar import recortes  # noqa: E402

# As mesmas regras do prever.py (ele é um script e não pode ser importado, então o laço dele é repetido aqui).
REVISAR_ABAIXO = 0.6  # confiança da qualidade abaixo disso: o dormente vai para revisão
ESPECIAIS = ("nao_avaliavel", "nao_madeira")  # classes que sempre vão para revisão
DETECCAO_INCERTA = 0.5  # o detector aceita a partir de 0,25; entre 0,25 e 0,5 vai para revisão
EXTENSOES = (".jpg", ".jpeg", ".png")  # as mesmas que a nossa API aceita


def carregar():
    """Carrega o classificador de qualidade e confere o detector na subida: devolve (pacote, versões, erros)."""
    erros = []
    pesos = RAIZ / "modelos" / "detector" / "weights" / "best.pt"
    arquivo = RAIZ / "modelos" / "qualidade.joblib"
    # A versão do detector é o começo do sha1 dos pesos: muda sozinha quando o detector é treinado de novo.
    versao_detector = f"best.pt {hashlib.sha1(pesos.read_bytes()).hexdigest()[:10]}" if pesos.exists() else None
    if versao_detector is None:
        erros.append("detector não encontrado em modelos/detector/weights/best.pt")
    pacote = joblib.load(arquivo) if arquivo.exists() else None
    if pacote is None:
        erros.append("classificador não encontrado em modelos/qualidade.joblib")
    elif pacote["versao"] != VERSAO:
        # Igual ao prever.py: modelo de outra versão das características não serve para prever.
        erros.append("modelos/qualidade.joblib foi treinado com outra versão das características: treine de novo")
    versao_qualidade = f"{pacote['data']} · {pacote['versao']}" if pacote else None
    return pacote, versao_detector, versao_qualidade, erros


PACOTE, VERSAO_DETECTOR, VERSAO_QUALIDADE, ERROS = carregar()
app = FastAPI(title="IA dos dormentes", docs_url=None, redoc_url=None)
# Uma análise por vez: o GrabCut e o YOLO já usam o processador todo, duas juntas só ficariam mais lentas.
trava = threading.Lock()


@app.get("/hc")
def saude():
    """200 com as versões quando os dois modelos carregaram; 503 com o motivo quando não."""
    corpo = {"status": "Unhealthy" if ERROS else "Healthy", "versaoDetector": VERSAO_DETECTOR,
             "versaoQualidade": VERSAO_QUALIDADE, "erros": ERROS}
    return JSONResponse(corpo, status_code=503 if ERROS else 200)


@app.post("/analisar")
def analisar(pedido: int = Form(...), foto: UploadFile = File(...)):
    """Acha cada dormente da foto e dá a qualidade de cada um; o número do pedido volta igual ("qual é qual")."""
    # Sem modelo, a IA não está pronta: 503 faz a nossa API deixar a foto em processamento e tentar depois.
    if ERROS:
        return JSONResponse({"pedido": pedido, "erro": "; ".join(ERROS)}, status_code=503)
    extensao = Path(foto.filename or "").suffix.lower()
    if extensao not in EXTENSOES:
        return JSONResponse({"pedido": pedido, "erro": f"extensão {extensao or '(nenhuma)'} não aceita"}, status_code=400)
    conteudo = foto.file.read()

    # A IA lê fotos de uma pasta: a foto vai para um arquivo temporário, apagado logo depois.
    with trava, tempfile.TemporaryDirectory() as pasta:
        arquivo = Path(pasta) / f"foto{extensao}"
        arquivo.write_bytes(conteudo)
        _, bgr, achados = next(recortes(arquivo))

        # Foto que não deu para ler ou sem dormente também é resposta (o prever.py faz igual), não erro.
        if bgr is None:
            return {"pedido": pedido, "versaoDetector": VERSAO_DETECTOR, "versaoQualidade": VERSAO_QUALIDADE,
                    "fotoLegivel": False, "largura": None, "altura": None, "dormentes": []}

        modelo = PACOTE["modelo"]
        dormentes = []
        # O mesmo laço do prever.py: características do recorte, classe pela regra do limiar e os motivos de revisar.
        for n, (caixa, conf, recorte) in enumerate(achados, 1):
            x1, y1, x2, y2 = map(round, caixa)
            motivos = ["detecção incerta"] if conf < DETECCAO_INCERTA else []
            chances = modelo.predict_proba([caracteristicas(recorte)])
            i = decidir(chances, modelo.classes_, PACOTE["atencao"], PACOTE["limiar"])[0]
            classe, confianca = str(modelo.classes_[i]), float(chances[0, i])
            if confianca < REVISAR_ABAIXO:
                motivos.append("qualidade incerta")
            if classe in ESPECIAIS:
                motivos.append(f"qualidade: {classe}")
            # Caixa encostada na borda da foto: o dormente pode estar cortado, e a forma vale menos.
            cortado = min(x1, y1) <= 2 or x2 >= bgr.shape[1] - 2 or y2 >= bgr.shape[0] - 2
            dormentes.append({"numero": n, "x1": x1, "y1": y1, "x2": x2, "y2": y2,
                              "confiancaDeteccao": round(float(conf), 4), "qualidade": classe,
                              "confiancaQualidade": round(confianca, 4), "cortado": bool(cortado), "revisar": motivos})

        return {"pedido": pedido, "versaoDetector": VERSAO_DETECTOR, "versaoQualidade": VERSAO_QUALIDADE,
                "fotoLegivel": True, "largura": int(bgr.shape[1]), "altura": int(bgr.shape[0]), "dormentes": dormentes}
