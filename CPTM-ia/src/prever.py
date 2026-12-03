"""Classifica cada dormente de madeira das fotos: CSV com uma linha por dormente (e uma por foto sem dormente
ou ilegível) e as fotos com as caixas desenhadas em <saida>_imagens/.

Uso: python src/prever.py <pasta ou foto> <saida.csv>
"""
import csv
import sys
from collections import Counter
from itertools import chain
from pathlib import Path

import cv2
import joblib
from ultralytics.utils.patches import imwrite

from comum import RAIZ, VERSAO, caracteristicas, decidir
from recortar import recortes

REVISAR_ABAIXO = 0.6  # confiança de um classificador abaixo disso: o dormente vai para revisão
ESPECIAIS = ("nao_avaliavel", "nao_madeira")  # classes que sempre vão para revisão


def numero(v):
    """Com vírgula decimal: o Excel em português lê como número."""
    return f"{v:.3f}".replace(".", ",")


if len(sys.argv) != 3:
    raise SystemExit(__doc__)
pacotes = {t: joblib.load(p) for t in ("qualidade", "tipo") if (p := RAIZ / "modelos" / f"{t}.joblib").exists()}
if not pacotes:
    raise SystemExit("Nenhum classificador em modelos/: rode antes random_forest.py qualidade")
for tarefa, pacote in pacotes.items():
    if pacote["versao"] != VERSAO:
        raise SystemExit(f"modelos/{tarefa}.joblib foi treinado com outra versão das características: treine de novo")
    print(f"{tarefa}: modelo de {pacote['data']}")

saida = Path(sys.argv[2])
imagens = saida.with_name(f"{saida.stem}_imagens")
if Path(sys.argv[1]).resolve() in imagens.resolve().parents:
    raise SystemExit("Salve a saída fora da pasta das fotos: senão as fotos anotadas são lidas na próxima vez")
fotos = recortes(sys.argv[1])
fotos = chain([next(fotos)], fotos)  # confere a entrada e o detector antes de apagar o CSV anterior
imagens.mkdir(parents=True, exist_ok=True)
try:
    arquivo = open(saida, "w", newline="", encoding="utf-8-sig")  # BOM: o Excel acerta os acentos
except PermissionError:
    raise SystemExit(f"Não deu para gravar {saida}: feche o arquivo no Excel")
cabecalho = ["foto", "dormente", "x1", "y1", "x2", "y2", "confianca_deteccao",
             *(c for t in pacotes for c in (t, f"confianca_{t}")), "cortado", "revisar"]
resumo = Counter()
with arquivo:
    tabela = csv.writer(arquivo, delimiter=";")
    tabela.writerow(cabecalho)
    for nome, bgr, dormentes in fotos:
        resumo["fotos"] += 1
        if bgr is None or not dormentes:  # a foto também vai para revisão: é via que ninguém inspecionou
            resumo["ilegíveis" if bgr is None else "sem dormente"] += 1
            tabela.writerow([nome, *[""] * (len(cabecalho) - 2), "foto ilegível" if bgr is None else "nenhum dormente"])
            continue
        escala = max(0.6, max(bgr.shape) / 1000)  # traço e número proporcionais à foto
        for n, (caixa, conf, recorte) in enumerate(dormentes, 1):
            x = [caracteristicas(recorte)]
            x1, y1, x2, y2 = map(round, caixa)
            linha = [nome, n, x1, y1, x2, y2, numero(conf)]
            motivos, alerta = ["detecção incerta"] if conf < 0.5 else [], False
            for tarefa, pacote in pacotes.items():
                modelo = pacote["modelo"]
                chances = modelo.predict_proba(x)
                i = decidir(chances, modelo.classes_, pacote["atencao"], pacote["limiar"])[0]
                classe, confianca = modelo.classes_[i], chances[0, i]
                linha += [classe, numero(confianca)]
                if confianca < REVISAR_ABAIXO:
                    motivos.append(f"{tarefa} incerta")
                if classe in ESPECIAIS:
                    motivos.append(f"{tarefa}: {classe}")
                alerta |= classe == pacote["atencao"]
            cortado = min(x1, y1) <= 2 or x2 >= bgr.shape[1] - 2 or y2 >= bgr.shape[0] - 2  # encosta na borda da foto
            tabela.writerow(linha + ["sim" if cortado else "", ", ".join(motivos)])
            resumo["dormentes"] += 1
            resumo["para revisar"] += bool(motivos)
            resumo["de atenção"] += alerta
            cor = (0, 0, 255) if alerta else (0, 200, 255) if motivos else (0, 170, 0)  # vermelho, amarelo, verde
            cv2.rectangle(bgr, (x1, y1), (x2, y2), cor, max(1, round(3 * escala)))  # os recortes já foram feitos
            cv2.putText(bgr, str(n), (x1 + 5, y2 - 5), cv2.FONT_HERSHEY_SIMPLEX, escala, cor, max(1, round(2 * escala)))
        f = min(1, 2000 / max(bgr.shape))  # foto anotada com até 2000 px: milhares de fotos de 12 MP não lotam o disco
        imwrite(str(imagens / f"{Path(nome).with_suffix('').as_posix().replace('/', '__')}.jpg"),
                cv2.resize(bgr, None, fx=f, fy=f, interpolation=cv2.INTER_AREA), [cv2.IMWRITE_JPEG_QUALITY, 85])
        print(f"{nome}: {len(dormentes)} dormentes")

print(", ".join(f"{v} {k}" for k, v in resumo.items()), f"-> {saida} e {imagens}")
