"""Lê as placas dos feixes na chegada da carga e confere cada campo com o pedido: pronto, conferir, não bate ou
não achado (veja o README). A IA sugere, a pessoa decide.

Uso: python src/ler_placa.py <foto> <pedidos.csv> <número do pedido> [saida.csv]
  pedidos.csv: separado por ;, com a coluna pedido e uma coluna por campo (fornecedor, ata, contrato, especie_classe,
  comprimento, tratamento, tratadora, inspetora, ano), escritos como na placa.
"""
import csv
import sys
import unicodedata
from difflib import SequenceMatcher

import cv2
import numpy as np

CONFIANCA = 0.97
LINHAS = (  # a tabela da placa CPTM, de cima para baixo: rótulo que abre a linha e campos do valor (separados por /)
    ("ATA", ("ata",)),
    ("ESSENCIA", ("especie_classe",)),
    ("COMPRIMENTO", ("comprimento",)),
    ("TRATAMENTO", ("tratamento", "tratadora")),
    ("INSP", ("inspetora", "ano")),  # 'EMPRESA INSP. / ANO': o EMPRESA também está em 'TRATAMENTO / EMPRESA'
)
CAMPOS = ("fornecedor", "ata", "contrato", "especie_classe", "comprimento", "tratamento", "tratadora", "inspetora", "ano")
TROCAS = str.maketrans("OIZSB", "01258")  # letras que o OCR troca por números: 'AROO224' bate com 'AR00224'


def normal(texto):
    """Só letras e números, maiúsculos e sem acento: 'Essência/' vira 'ESSENCIA'."""
    texto = unicodedata.normalize("NFKD", texto.upper()).encode("ascii", "ignore").decode()
    return "".join(c for c in texto if c.isalnum())


def comeca(texto, rotulo):
    """Se o texto começa pelo rótulo, tolerando um erro de leitura a cada 5 letras."""
    return SequenceMatcher(None, normal(texto)[:len(rotulo)], rotulo).ratio() >= 0.8


def juntar(caixas):
    """Texto e confiança de caixas de várias linhas, na ordem de leitura."""
    linhas = []
    for c in sorted(caixas, key=lambda c: c[1]):
        if linhas and (c[1] + c[3]) / 2 < linhas[-1][-1][3]:  # centro antes do fim da linha anterior: mesma linha
            linhas[-1].append(c)
        else:
            linhas.append([c])
    linhas = [" ".join(c[4] for c in sorted(linha)) for linha in linhas]
    return linhas, min((c[5] for c in caixas), default=0.0)


def ler_placa(caixas):
    """{campo: (lido, confiança)} de uma placa, a partir das caixas de texto (x1, y1, x2, y2, texto, confiança)."""
    if not caixas:
        return {}
    cptm = next((c for c in caixas if "CPTM" in normal(c[4])), None)
    meio = (cptm[0] + cptm[2]) / 2 - (cptm[2] - cptm[0]) * 0.2 if cptm else np.mean([c[0] for c in caixas])
    rotulos = [c for c in caixas if (c[0] + c[2]) / 2 < meio]  # coluna da esquerda
    valores = [c for c in caixas if (c[0] + c[2]) / 2 >= meio]
    altura = np.median([c[3] - c[1] for c in caixas])
    lido = {}
    if contrato := next((c for c in caixas if comeca(c[4], "CONTRATO")), None):  # plaquinha embaixo da tabela
        linha = [c for c in caixas if c[0] >= contrato[0] and abs(c[1] + c[3] - contrato[1] - contrato[3]) < altura]
        texto, conf = juntar(linha)
        lido["contrato"] = (" ".join(texto).partition(" ")[2], conf)  # sem o rótulo, que o OCR pode juntar ao número
        valores = [c for c in valores if (c[1] + c[3]) / 2 < contrato[1] - altura / 2]
    topos = []  # (topo da célula do rótulo, campos)
    for rotulo, campos in LINHAS:
        if (c := next((c for c in rotulos if comeca(c[4], rotulo) or len(rotulo) > 3 and rotulo in normal(c[4])),
                      None)) is None:
            continue
        acima = [r for r in rotulos if r[3] <= c[1] + altura / 2 and c[1] - r[3] < altura * 0.8 and r is not c]
        topos.append((min(r[1] for r in acima) if rotulo == "INSP" and acima else c[1], campos))  # EMPRESA de cima
    topos.sort()
    # centro de cada linha da tabela: o meio da célula do rótulo, que pode ter duas linhas ('ESSÊNCIA/' 'CLASSE')
    centros = []
    for i, (topo, campos) in enumerate(topos):
        fim = topos[i + 1][0] if i + 1 < len(topos) else topo + altura * 2.5
        celula = [r for r in rotulos if topo - altura / 2 <= r[1] < fim - altura / 2]
        base = max((r[3] for r in celula), default=topo + altura)
        centros.append(((topo + base) / 2, (base - topo) / 2 + altura / 2, campos))  # centro, alcance, campos
    porlinha = {i: [] for i in range(len(centros))}
    for c in valores:  # cada valor vai para a linha de centro mais perto; fora do alcance dela (título), fica de fora
        y = (c[1] + c[3]) / 2
        if centros and abs(y - centros[i := min(porlinha, key=lambda i: abs(y - centros[i][0]))][0]) < centros[i][1]:
            porlinha[i].append(c)
    if topos:
        usados = sum(porlinha.values(), [])
        titulo = [c for c in valores + rotulos if (cptm is None or c[1] > cptm[3] - altura / 2) and
                  c[3] < topos[0][0] + altura / 2 and c is not cptm and c not in usados]
        texto, conf = juntar(titulo)
        lido["fornecedor"] = (" ".join(texto), conf)
    for i, (_, _, campos) in enumerate(centros):
        linhas, conf = juntar(porlinha[i])
        if len(campos) == 2:  # 'CCA' + 'GRANOSKI' em duas linhas, ou 'UFV / 2025'
            partes = linhas if len(linhas) == 2 else " ".join(linhas).split("/", 1)
            for campo, parte in zip(campos, partes):
                lido[campo] = (parte.strip(" /"), conf)
        elif linhas:
            lido[campos[0]] = (" ".join(linhas), conf)
    return lido


def situacao(lido, conf, esperado):
    if not normal(lido):
        return "não achado"
    if normal(lido).translate(TROCAS) != normal(esperado).translate(TROCAS):  # pedido em branco: nada a comparar
        return "não bate" if esperado and conf >= 0.5 else "conferir"  # quase ilegível: não dá para dizer que é outro
    return "pronto" if conf >= CONFIANCA else "conferir"


def caixas_de(leitor, imagem):
    return [(*np.min(q, 0), *np.max(q, 0), texto, conf) for q, texto, conf in leitor.readtext(imagem)]


if __name__ == "__main__":
    if len(sys.argv) not in (4, 5):
        raise SystemExit(__doc__)
    import easyocr  # demora para carregar: só depois de conferir os argumentos

    try:
        with open(sys.argv[2], newline="", encoding="utf-8-sig") as f:
            pedidos = {(p.get("pedido") or "").strip(): p for p in csv.DictReader(f, delimiter=";")}
    except OSError:
        raise SystemExit(f"Não deu para abrir {sys.argv[2]}")
    if (pedido := pedidos.get(sys.argv[3])) is None:
        raise SystemExit(f"Pedido {sys.argv[3]} não está em {sys.argv[2]} (separado por ;, com a coluna pedido)")
    if faltando := [c for c in CAMPOS if c not in pedido]:
        raise SystemExit(f"Faltam em {sys.argv[2]} as colunas {', '.join(faltando)}")
    try:  # np.fromfile: o cv2.imread não abre caminho com acento no Windows
        foto = cv2.imdecode(np.fromfile(sys.argv[1], np.uint8), cv2.IMREAD_COLOR)
    except (OSError, cv2.error):
        foto = None
    if foto is None:
        raise SystemExit(f"Não deu para ler {sys.argv[1]}")

    leitor = easyocr.Reader(["pt"], verbose=False)
    textos = leitor.readtext(foto)
    # cada placa começa pelo CPTM do topo: recorta em volta dele, endireita e lê de novo ampliada (CPTM a 300 px)
    ancoras = sorted((caixa for caixa, texto, _ in textos if "CPTM" in normal(texto)),
                     key=lambda c: (min(y for _, y in c), min(x for x, _ in c)))
    if not ancoras:
        raise SystemExit(f"Nenhuma placa CPTM em {sys.argv[1]}")
    linhas = []
    for n, canto in enumerate(ancoras, 1):
        x1, x2, y1 = min(x for x, _ in canto), max(x for x, _ in canto), min(y for _, y in canto)
        w, meio = x2 - x1, (x1 + x2) / 2
        a, b, c, d = (max(0, round(v)) for v in (meio - 1.8 * w, y1 - 0.5 * w, meio + 1.8 * w, y1 + 4.2 * w))
        # inclinação da placa: a dos textos dela que o OCR achou tortos (os retos ele devolve a 0 grau)
        angulos = [np.degrees(np.arctan2(q[1][1] - q[0][1], q[1][0] - q[0][0])) for q, _, _ in textos
                   if a < q[0][0] < c and b < q[0][1] < d]
        angulo = np.median(angulos or [0])  # mediana: um texto torto sozinho não gira a placa
        placa = foto[b:d, a:c]
        placa = cv2.warpAffine(placa, cv2.getRotationMatrix2D((placa.shape[1] / 2, placa.shape[0] / 2), angulo, 1),
                               placa.shape[1::-1], borderMode=cv2.BORDER_REPLICATE)
        placa = cv2.resize(placa, None, fx=300 / w, fy=300 / w, interpolation=cv2.INTER_CUBIC)
        lido = ler_placa(caixas_de(leitor, placa))
        print(f"Placa {n}" + (" (pequena na foto: fotografe mais perto)" if w < 80 else ""))
        for campo in CAMPOS:
            texto, conf = lido.get(campo, ("", 0.0))
            esperado = (pedido.get(campo) or "").strip()
            linhas.append([n, campo, texto, f"{conf:.2f}".replace(".", ","), esperado, situacao(texto, conf, esperado)])
            print(f"  {campo:15} {linhas[-1][5]:11} {texto!r:38} pedido {esperado!r}, confiança {linhas[-1][3]}")
    if len(sys.argv) == 5:
        try:
            with open(sys.argv[4], "w", newline="", encoding="utf-8-sig") as f:
                csv.writer(f, delimiter=";").writerows([["placa", "campo", "lido", "confianca", "pedido", "situacao"],
                                                        *linhas])
        except PermissionError:
            raise SystemExit(f"Não deu para gravar {sys.argv[4]}: feche o arquivo no Excel")
