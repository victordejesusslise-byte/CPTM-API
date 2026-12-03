"""Recorta os dormentes que o dataset já marcou direto nas pastas de classe, sem rotular à mão.

Uso: python src/rotular.py <dataset> <tarefa> <classe do dataset[=pasta]>...
  ex.: python src/rotular.py dados\\bruto\\trilhos qualidade "cracked sleeper=trincado" "good sleeper=bom"

Rode depois do detector.py preparar do mesmo dataset: só entram as fotos que ele copiou (as repetidas ficam
de fora), e as que ele pôs no teste vão para dados/<tarefa>_teste/. Cada recorte vira
dados/<tarefa>[_teste]/<pasta>/<dataset>/<foto>__<n>.png; os recortes anteriores do mesmo dataset são apagados.
"""
import shutil
import sys
from collections import Counter
from pathlib import Path

from ultralytics.utils.patches import imread

from detector import DETECCAO, RAIZ, caixa, classes_do, fotos_em
from recortar import recorte

if len(sys.argv) < 4:
    raise SystemExit(__doc__)
origem, tarefa = Path(sys.argv[1]), sys.argv[2]
pastas = {classe: pasta or classe for classe, _, pasta in (a.partition("=") for a in sys.argv[3:])}
ids = classes_do(origem, pastas)
divisao = {f.stem: alvo for alvo in ("train", "val", "test") for f in fotos_em(DETECCAO / alvo / "images" / origem.name)}
if not divisao:
    raise SystemExit(f"Nenhuma foto: rode antes detector.py preparar {origem} <classes de madeira>"
                     " (se rodou, as fotos são todas repetidas de outro dataset preparado antes)")
for velha in (p for t in (tarefa, f"{tarefa}_teste") for p in (RAIZ / "dados" / t).glob(f"*/{origem.name}")):
    shutil.rmtree(velha)  # senão, com outro mapeamento de classes, o mesmo recorte fica em duas pastas

contagem = Counter()
for imagem in (f for d in sorted(origem.glob("*/images")) for f in fotos_em(d)):
    if (alvo := divisao.get(imagem.stem)) is None:
        continue  # repetida de outra foto: o preparar deixou de fora
    rotulo = imagem.parents[1] / "labels" / f"{imagem.stem}.txt"
    if (bgr := imread(imagem)) is None:  # como o YOLO lê: o recorte sai igual ao do recortar.py
        print(f"Não deu para ler {imagem}")
        continue
    altura, largura = bgr.shape[:2]
    for n, linha in enumerate(rotulo.read_text().splitlines() if rotulo.exists() else []):
        if (classe := ids.get(linha.partition(" ")[0])) is None:
            continue
        cx, cy, w, h = caixa(linha.split()[1:])
        x1, y1 = max(0, (cx - w / 2) * largura), max(0, (cy - h / 2) * altura)
        x2, y2 = min(largura, (cx + w / 2) * largura), min(altura, (cy + h / 2) * altura)
        if min(x2 - x1, y2 - y1) < 16:
            continue  # caixa minúscula: não dá para ver a madeira
        destino = RAIZ / "dados" / (f"{tarefa}_teste" if alvo == "test" else tarefa) / pastas[classe] / origem.name
        destino.mkdir(parents=True, exist_ok=True)
        recorte(bgr, (x1, y1, x2, y2)).save(destino / f"{imagem.stem}__{n}.png")
        contagem[destino.relative_to(RAIZ).as_posix()] += 1

for pasta, n in sorted(contagem.items()):
    print(f"{pasta}: {n} recortes")
