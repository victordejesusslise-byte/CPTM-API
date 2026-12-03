"""Compara Árvore de Decisão e Random Forest em cada tarefa, nas mesmas divisões da validação cruzada.

Uso: python src/comparar.py [tarefas...]   (sem tarefa: qualidade e tipo)
"""
import sys

import numpy as np
from sklearn.metrics import f1_score, recall_score

from arvore_decisao import arvore
from comum import avaliar, carregar
from random_forest import floresta

for tarefa in sys.argv[1:] or ("qualidade", "tipo"):
    X, y, grupos, _ = carregar(tarefa)
    classes = np.unique(y)
    w = max([10, *map(len, classes)])
    print(f"\n{tarefa} ({len(y)} recortes): recall de cada classe e F1-macro")
    print(" " * 18, *(f"{c:>{w}}" for c in classes), f"{'F1-macro':>{w}}")
    for nome, modelo in (("Árvore de Decisão", arvore), ("Random Forest", floresta)):
        previsto = classes[avaliar(modelo, X, y, grupos).argmax(1)]
        recall = recall_score(y, previsto, labels=classes, average=None)
        print(f"{nome:18}", *(f"{r:{w}.2f}" for r in recall), f"{f1_score(y, previsto, average='macro'):{w}.2f}")
