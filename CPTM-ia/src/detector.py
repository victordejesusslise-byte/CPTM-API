"""Detector de dormentes de madeira (YOLO, uma classe só).

Uso:
  python src/detector.py preparar <dataset> <classes de madeira...>   (uma vez por dataset)
  python src/detector.py treinar
"""
import shutil
import sys
from collections import Counter
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter
from ultralytics import YOLO
from ultralytics.utils import YAML

from comum import RAIZ

DETECCAO = RAIZ / "dados" / "deteccao"


def caixa(valores):
    """Caixa (cx cy w h) ou polígono (x1 y1 x2 y2 ...), de 0 a 1 -> cx, cy, w, h."""
    v = [float(x) for x in valores]
    if len(v) > 4:
        xs, ys = v[0::2], v[1::2]
        v = [(min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2, max(xs) - min(xs), max(ys) - min(ys)]
    return v


def classes_do(origem, classes):
    """{id: nome} das classes pedidas, pelo data.yaml do dataset (nomes em lista ou em dicionário)."""
    nomes = YAML.load(origem / "data.yaml")["names"]
    nomes = nomes if isinstance(nomes, dict) else dict(enumerate(nomes))
    if faltando := set(classes) - set(nomes.values()):
        raise SystemExit(f"Classes {faltando} não existem no dataset. Disponíveis: {list(nomes.values())}")
    return {str(i): nome for i, nome in nomes.items() if nome in classes}


def fotos_em(pasta):
    """Imagens da pasta e das subpastas, sem o desktop.ini e o Thumbs.db que o Windows cria."""
    return sorted(f for f in pasta.rglob("*") if f.suffix.lower() in (".jpg", ".jpeg", ".png", ".bmp", ".webp", ".tif", ".tiff"))


def miniatura(foto):
    """Detalhe fino da foto em 64x64 cinza (brita, veios), sem o desenho geral que toda foto de via repete.

    A mesma foto redimensionada, recomprimida ou clareada dá quase a mesma miniatura; fotos diferentes, não.
    """
    g = Image.open(foto).convert("L").resize((64, 64))
    m = (np.asarray(g, np.float32) - np.asarray(g.filter(ImageFilter.GaussianBlur(2)), np.float32)).ravel()
    return (m - m.mean()) / (m.std() * 64 + 1e-6)  # norma 1: o produto de duas miniaturas é a correlação


def preparar(origem, classes):
    """Copia um dataset YOLO para dados/deteccao/<divisão>/images/<dataset>/ só com as caixas de madeira.

    Fotos sem madeira entram vazias. A cópia anterior do mesmo dataset é apagada antes. Foto quase igual a
    outra já copiada (deste ou de outro dataset) fica de fora: senão a mesma foto cai no treino e na
    validação, e as métricas mentem.
    """
    ids = classes_do(origem, classes)
    for pasta in (DETECCAO / a / p / origem.name for a in ("train", "val", "test") for p in ("images", "labels")):
        shutil.rmtree(pasta, ignore_errors=True)
        pasta.mkdir(parents=True)
    fotos = [(alvo, imagem) for divisao, alvo in (("train", "train"), ("valid", "val"), ("val", "val"), ("test", "test"))
             for imagem in fotos_em(origem / divisao / "images")]
    novas = np.array([miniatura(f) for _, f in fotos], np.float32).reshape(-1, 4096)
    vistas = np.array([miniatura(f) for f in fotos_em(DETECCAO)], np.float32).reshape(-1, 4096)
    repetida = (novas @ vistas.T).max(1, initial=0) > 0.97
    repetida |= np.triu(novas @ novas.T > 0.97, 1).any(0)  # igual a uma anterior do mesmo dataset

    resumo = Counter()
    for (alvo, imagem), pular in zip(fotos, repetida):
        if pular:
            resumo[alvo, "repetidas"] += 1
            continue
        rotulo = imagem.parents[1] / "labels" / f"{imagem.stem}.txt"
        linhas = rotulo.read_text().splitlines() if rotulo.exists() else []
        madeira = [" ".join(map(str, [0, *caixa(l.split()[1:])])) for l in linhas if l.partition(" ")[0] in ids]
        shutil.copy(imagem, DETECCAO / alvo / "images" / origem.name / imagem.name)
        (DETECCAO / alvo / "labels" / origem.name / f"{imagem.stem}.txt").write_text("\n".join(madeira))
        resumo.update({(alvo, "fotos"): 1, (alvo, "caixas"): len(madeira), (alvo, "sem madeira"): not madeira,
                       (alvo, "sem marcação"): not "".join(linhas).strip()})
    (DETECCAO / "data.yaml").write_text("train: train/images\nval: val/images\ntest: test/images\nnames:\n  0: dormente_madeira\n")

    colunas = ("fotos", "caixas", "sem madeira", "sem marcação", "repetidas")
    print(f"{origem.name} -> dados/deteccao/\n{'':6}", *(f"{c:>12}" for c in colunas))
    for alvo in ("train", "val", "test"):
        print(f"{alvo:6}", *(f"{resumo[alvo, c]:12}" for c in colunas))


def treinar():
    """Treina, mede no teste (fotos que o treino nunca viu) e lista fotos com dormente que o dataset não marcou."""
    dados = str(DETECCAO / "data.yaml")
    YOLO("yolo26n.pt").train(data=dados, project=str(RAIZ / "modelos"), name="detector", exist_ok=True)
    melhor = YOLO(RAIZ / "modelos" / "detector" / "weights" / "best.pt")
    if any((DETECCAO / "test" / "images").glob("*/*")):
        melhor.val(data=dados, split="test", project=str(RAIZ / "modelos" / "detector"), name="teste", exist_ok=True)

    print("\nFotos em que o detector acha mais dormentes de madeira do que o dataset marcou (confira se faltou marcar):")
    for r in melhor.predict(str(DETECCAO / "*" / "images" / "*" / "*"), conf=0.5, stream=True, verbose=False):
        foto = Path(r.path)
        marcados = len((foto.parents[2] / "labels" / foto.parent.name / f"{foto.stem}.txt").read_text().splitlines())
        if len(r.boxes) > marcados:
            print(f"  {foto.relative_to(DETECCAO)}: {marcados} marcados, {len(r.boxes)} achados")


if __name__ == "__main__":
    match sys.argv[1:]:
        case ["preparar", origem, *classes] if classes:
            preparar(Path(origem), classes)
        case ["treinar"]:
            treinar()
        case _:
            raise SystemExit(__doc__)
