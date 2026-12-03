"""O que os modelos compartilham: características da imagem, leitura dos dados, avaliação e treino."""
import contextlib
import hashlib
import inspect
import io
import sys
from datetime import datetime
from pathlib import Path

import joblib
import numpy as np
from PIL import Image
from skimage import color, feature, measure, morphology
from sklearn.metrics import classification_report, confusion_matrix
from sklearn.model_selection import LeaveOneGroupOut, StratifiedGroupKFold, cross_val_predict
from sklearn.tree import export_text

RAIZ = Path(__file__).resolve().parents[1]
GLCM = ("contrast", "homogeneity", "energy", "correlation")
NOMES = (
    [f"lbp_{i}" for i in range(10)]
    + [f"glcm_{p}_{d}" for p in GLCM for d in ("horizontal", "vertical")]
    + [f"{c}_{i}" for c in ("matiz", "saturacao", "brilho") for i in range(8)]
    + ["bordas", "forma_ocupacao", "forma_solidez", "forma_aspereza"]
)


def caracteristicas(recorte):
    """Recorte (imagem PIL) -> textura (LBP e GLCM), cor (HSV), rachaduras (bordas) e forma, medidas só no dormente.

    O recorte é deitado e escalado para o dormente ter 64 px de largura: a mesma madeira dá os mesmos números
    qualquer que seja a distância da câmera ou a folga da caixa. Só contam os pixels da silhueta (canal alfa),
    longe da borda dela: brita e trilho dentro da caixa ficam de fora. Sem silhueta, ou se ela cobre menos de
    30% do recorte (falhou), conta a caixa toda e a forma fica desconhecida.
    """
    if recorte.height > recorte.width:
        recorte = recorte.transpose(Image.Transpose.ROTATE_90)
    alfa = np.asarray(recorte.getchannel("A")) > 127 if "A" in recorte.getbands() else None
    if alfa is not None and alfa.mean() < 0.3:  # silhueta falhou (ex.: madeira cinza sobre brita cinza)
        alfa = None
    largura = recorte.height if alfa is None else alfa.sum() / alfa.any(0).sum()  # do dormente, não da caixa
    tamanho = (round(recorte.width * 64 / largura), round(recorte.height * 64 / largura))
    rgb = np.asarray(recorte.convert("RGB").resize(tamanho))  # RGB à parte: o Pillow estraga a cor sob alfa baixo
    dentro, formato = np.ones(rgb.shape[:2], bool), [np.nan] * 3
    if alfa is not None:
        alfa = np.asarray(recorte.getchannel("A").resize(tamanho)) > 127
        dentro = morphology.erosion(alfa, np.ones((9, 9), bool))
        k = tamanho[0] // 10  # emenda o que os trilhos cortam; a margem vazia impede de "consertar" a ponta quebrada
        formato = forma(morphology.closing(np.pad(alfa, ((0, 0), (k, k))), np.ones((1, k), bool))[:, k:-k])

    cinza = (color.rgb2gray(rgb) * 255).astype(np.uint8)
    lbp = feature.local_binary_pattern(cinza, P=8, R=1, method="uniform")
    niveis = np.where(dentro, cinza // 8, 32)  # nível 32 = fora do dormente, cortado da GLCM
    glcm = feature.graycomatrix(niveis, [1], [0, np.pi / 2], levels=33, symmetric=True)[:32, :32]
    hsv, n = color.rgb2hsv(rgb), max(dentro.sum(), 1)
    return np.concatenate([
        np.histogram(lbp[dentro], bins=10, range=(0, 10))[0] / n,
        *(feature.graycoprops(glcm, p).ravel() for p in GLCM),
        *(np.histogram(hsv[dentro, c], bins=8, range=(0, 1))[0] / n for c in range(3)),
        [feature.canny(cinza, sigma=1)[dentro].mean()],  # sigma 1: trincas a partir de ~4 mm
        formato,
    ])


def forma(dormente):
    """Silhueta -> parte do recorte que é dormente, solidez (cai com pedaço faltando) e aspereza da borda (sobe com quebra)."""
    casca = morphology.convex_hull_image(dormente)
    return [dormente.mean(), dormente.sum() / casca.sum(), measure.perimeter(dormente) / measure.perimeter(casca)]


# Muda sozinha quando o código das características muda: modelo de outra versão não serve para prever.
VERSAO = hashlib.sha1(f"{NOMES}{inspect.getsource(caracteristicas)}{inspect.getsource(forma)}".encode()).hexdigest()[:10]


def carregar(tarefa):
    """dados/<tarefa>/<classe>/[<fonte>/]<grupo>__<n>.png -> características, classes, grupos e fontes.

    Grupo: o nome antes do primeiro __, sem o .rf.<código> das cópias aumentadas do Roboflow (a foto, ou o
    trecho se a foto se chama <trecho>__<foto>). Fonte: a subpasta da classe (o dataset), se houver.
    """
    pasta = RAIZ / "dados" / tarefa
    caminhos = sorted(pasta.glob("*/**/*.png"))
    partes = [p.relative_to(pasta).parts for p in caminhos]
    y = np.array([c[0] for c in partes])
    fontes = np.array([c[1] if len(c) > 2 else "sem fonte" for c in partes])
    grupos = np.array([p.stem.split("__")[0].split(".rf.")[0] for p in caminhos])
    X = np.array([caracteristicas(Image.open(p)) for p in caminhos]).reshape(-1, len(NOMES))

    lista = np.unique(fontes)
    w = max([10, *map(len, lista)])
    print(f"\ndados/{tarefa}/: {len(y)} recortes de {len(set(grupos))} grupos (fotos ou trechos)")
    print(f"{'classe':20}{'recortes':>9}{'grupos':>8}{'sem forma':>10}", *(f"{f:>{w}}" for f in lista))
    for c in np.unique(y):
        e = y == c
        g = len(set(grupos[e]))
        print(f"{c:20}{e.sum():9}{g:8}{np.isnan(X[e, -1]).sum():10}", *(f"{np.sum(e & (fontes == f)):{w}}" for f in lista),
              "  <- menos de 15 grupos: recall pouco confiável" if g < 15 else "")
    return X, y, grupos, fontes


def avaliar(modelo, X, y, grupos):
    """Chance de cada classe (colunas em ordem alfabética) na validação cruzada em 5 partes, sem dividir um grupo."""
    if len(set(y)) < 2 or len(set(grupos)) < 5:
        raise SystemExit("A validação cruzada precisa de pelo menos 2 classes e 5 grupos (fotos ou trechos): veja a contagem acima")
    return cross_val_predict(modelo, X, y, groups=grupos, cv=StratifiedGroupKFold(5), method="predict_proba")


def decidir(chances, classes, atencao, limiar):
    """Índice da classe de cada linha: a mais provável, ou a de atenção sempre que a chance dela chega ao limiar."""
    if atencao is None:
        return chances.argmax(1)
    i = list(classes).index(atencao)
    return np.where(chances[:, i] >= limiar, i, chances.argmax(1))


def explicar(modelo):
    """A Árvore de Decisão inteira, ou as características que mais pesam no Random Forest."""
    if hasattr(modelo, "tree_"):
        return export_text(modelo, feature_names=NOMES)
    pesos = sorted(zip(modelo.feature_importances_, NOMES), reverse=True)[:10]
    return "Características que mais pesam:\n" + "\n".join(f"  {p:.3f}  {nome}" for p, nome in pesos)


class Eco(io.StringIO):
    """Mostra na tela e guarda o que foi impresso."""
    def write(self, texto):
        sys.__stdout__.write(texto)
        return super().write(texto)


def treinar(modelo, tarefa, atencao=None, meta="0.9"):
    """Avalia, treina com tudo, mede em dados/<tarefa>_teste/ (se houver) e salva modelos/<tarefa>.joblib, com o
    relatório (o que sai na tela) em modelos/<tarefa>.txt; cada treino fica também em modelos/historico/.
    Com uma classe de atenção, ela ganha um limiar de chance para achar pelo menos a fração meta dela (recall).
    """
    try:
        if not 0 < (meta := float(meta.replace(",", "."))) <= 1:
            raise ValueError
    except ValueError:
        raise SystemExit("O recall mínimo vai de 0 a 1, ex.: 0,9")
    data = datetime.now()
    with contextlib.redirect_stdout(eco := Eco()):
        print(f"{tarefa}: {type(modelo).__name__}, treinado em {data:%d/%m/%Y %H:%M}, características {VERSAO}")
        X, y, grupos, fontes = carregar(tarefa)
        classes = np.unique(y)
        if atencao is not None and atencao not in classes:
            raise SystemExit(f"Não existe a classe {atencao} em dados/{tarefa}/")
        chances = avaliar(modelo, X, y, grupos)
        limiar = None if atencao is None else np.quantile(chances[y == atencao, list(classes).index(atencao)], 1 - meta, method="lower")
        if limiar == 0:
            raise SystemExit(f"Para achar {meta:.0%} dos {atencao}, o modelo marcaria todo dormente: baixe a meta ou junte mais dados")
        if atencao is not None:
            print(f"Limiar: {atencao} quando for a mais provável ou a chance dela for pelo menos {limiar:.3f} "
                  f"(para achar {meta:.0%} dos {atencao}; aqui o recall dela passa da meta por construção, vale o do teste final)")
        previsto = classes[decidir(chances, classes, atencao, limiar)]
        print(classification_report(y, previsto, zero_division=0))
        print("Matriz de confusão (linha = real, coluna = previsto):", *classes)
        print(confusion_matrix(y, previsto))
        if len(set(fontes)) > 1:  # muito pior que acima: o modelo aprendeu a câmera de cada fonte, não a madeira
            chances = cross_val_predict(modelo, X, y, groups=fontes, cv=LeaveOneGroupOut(), method="predict_proba")
            print("\nCom uma fonte inteira de fora do treino de cada vez:")
            print(classification_report(y, classes[decidir(chances, classes, atencao, limiar)], zero_division=0))

        modelo.fit(X, y)
        if (RAIZ / "dados" / f"{tarefa}_teste").exists():
            X, y, grupos_teste, _ = carregar(f"{tarefa}_teste")
            if comuns := set(grupos) & set(grupos_teste):
                print(f"Atenção: grupos no treino e no teste ao mesmo tempo, o teste não vale: {', '.join(sorted(comuns)[:5])}")
            if len(y):
                print("Teste final, em fotos fora do treino (não ajuste o modelo por ele):")
                print(classification_report(y, classes[decidir(modelo.predict_proba(X), classes, atencao, limiar)], zero_division=0))
        print(explicar(modelo))

    pacote = {"modelo": modelo, "versao": VERSAO, "atencao": atencao, "limiar": limiar, "data": f"{data:%d/%m/%Y %H:%M}"}
    (RAIZ / "modelos" / "historico").mkdir(parents=True, exist_ok=True)
    for base in (RAIZ / "modelos" / tarefa, RAIZ / "modelos" / "historico" / f"{tarefa}_{data:%Y-%m-%d_%H%M%S}"):
        joblib.dump(pacote, f"{base}.joblib")
        Path(f"{base}.txt").write_text(eco.getvalue(), encoding="utf-8")
