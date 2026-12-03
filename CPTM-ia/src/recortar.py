"""Acha cada dormente de madeira com o detector e salva o recorte em dados/recortes/<foto>__<n>.png.

Uso: python src/recortar.py <pasta ou foto>   (fotos em subpastas viram <subpasta>__<foto>__<n>.png)
"""
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image
from ultralytics import YOLO
from ultralytics.utils.patches import imread

from detector import RAIZ, fotos_em


def silhueta(bgr, caixa):
    """Máscara do dormente na caixa, por GrabCut: a brita dos lados compridos da caixa ensina o que é fundo."""
    x1, y1, x2, y2 = map(round, caixa)
    # folga de 1/4 da largura só nos lados compridos: nas pontas o dormente pode passar da caixa (entre os trilhos)
    mx, my = (0, (y2 - y1) // 4) if x2 - x1 >= y2 - y1 else ((x2 - x1) // 4, 0)
    a, b = max(0, x1 - mx), max(0, y1 - my)
    janela = bgr[b:y2 + my, a:x2 + mx]
    f = min(1, 80 / max(1, min(x2 - x1, y2 - y1)))  # GrabCut é lento: roda com o dormente a ~80 px de largura
    pequena = cv2.resize(janela, None, fx=f, fy=f, interpolation=cv2.INTER_AREA)
    mascara = np.zeros(pequena.shape[:2], np.uint8)  # fora da caixa: fundo
    c1, l1, c2, l2 = (round(v * f) for v in (x1 - a, y1 - b, x2 - a, y2 - b))
    mascara[l1:l2, c1:c2] = cv2.GC_PR_FGD
    # miolo da caixa (1/5 da largura, 4/5 do comprimento): dormente certo; sem ele, brita da cor da madeira apagava tudo
    h5, w5 = (l2 - l1) // 5, (c2 - c1) // 5
    if c2 - c1 >= l2 - l1:
        mascara[l1 + 2 * h5:l2 - 2 * h5, c1 + w5 // 2:c2 - w5 // 2] = cv2.GC_FGD
    else:
        mascara[l1 + h5 // 2:l2 - h5 // 2, c1 + 2 * w5:c2 - 2 * w5] = cv2.GC_FGD
    cv2.setRNGSeed(0)  # o GrabCut sorteia o começo: com semente fixa, o mesmo dormente dá sempre a mesma silhueta
    try:
        cv2.grabCut(pequena, mascara, None, None, None, 3, cv2.GC_INIT_WITH_MASK)
    except cv2.error:  # a caixa ocupa a foto toda: não sobra fundo, a forma fica desconhecida
        return None
    # 1 e 3 = (provável) dormente -> opaco; fundo fica semitransparente para continuar visível na hora de rotular
    mascara = cv2.resize((mascara % 2).astype(np.float32), janela.shape[1::-1]) > 0.5
    return Image.fromarray(mascara[y1 - b:y2 - b, x1 - a:x2 - a].astype(np.uint8) * 191 + 64)


def recorte(bgr, caixa):
    """Recorte do dormente com a silhueta no canal alfa (sem alfa: a forma fica desconhecida)."""
    x1, y1, x2, y2 = map(round, caixa)
    pedaco = Image.fromarray(bgr[y1:y2, x1:x2, ::-1])  # BGR -> RGB
    if (mascara := silhueta(bgr, caixa)) is not None:
        pedaco.putalpha(mascara)
    return pedaco


def recortes(entrada):
    """Para cada foto da pasta (e subpastas) ou para a foto dada, gera (nome relativo, foto BGR ou None se não deu
    para ler, [(caixa x1 y1 x2 y2, confiança do detector, recorte), ...] em ordem ao longo da via)."""
    entrada = Path(entrada)
    if not (fotos := fotos_em(entrada) if entrada.is_dir() else [entrada] if entrada.exists() else []):
        raise SystemExit(f"Nenhuma foto em {entrada}")
    if not (pesos := RAIZ / "modelos" / "detector" / "weights" / "best.pt").exists():
        raise SystemExit("Nenhum detector em modelos/detector/: rode antes detector.py treinar")
    detector = YOLO(pesos)
    for foto in fotos:
        nome = foto.relative_to(entrada).as_posix() if entrada.is_dir() else foto.name
        if (bgr := imread(foto)) is None:  # lê como o YOLO; None se o arquivo estiver vazio ou corrompido
            yield nome, None, []
            continue
        # conf 0.25: perder um dormente é pior que um alarme falso (entre 0.25 e 0.5 ele vai para revisão)
        r = detector.predict(bgr, conf=0.25, verbose=False)[0]
        caixas = [(c, conf) for c, conf in zip(r.boxes.xyxy.tolist(), r.boxes.conf.tolist())
                  if min(c[2] - c[0], c[3] - c[1]) >= 16]  # caixa minúscula: o treino (rotular.py) também descarta
        deitados = 2 * sum(x2 - x1 > y2 - y1 for (x1, y1, x2, y2), _ in caixas) >= len(caixas)  # a via corre na vertical
        caixas.sort(key=lambda c: c[0][1] if deitados else c[0][0])
        yield nome, bgr, [(caixa, conf, recorte(bgr, caixa)) for caixa, conf in caixas]


if __name__ == "__main__":
    if len(sys.argv) != 2:
        raise SystemExit(__doc__)
    destino = RAIZ / "dados" / "recortes"
    destino.mkdir(parents=True, exist_ok=True)
    for nome, bgr, dormentes in recortes(sys.argv[1]):
        if bgr is None:
            print(f"Não deu para ler {nome}")
        for n, (_, _, pedaco) in enumerate(dormentes, 1):  # PNG não perde nada: treino vê o mesmo recorte que o prever.py
            pedaco.save(destino / f"{Path(nome).with_suffix('').as_posix().replace('/', '__')}__{n}.png")
