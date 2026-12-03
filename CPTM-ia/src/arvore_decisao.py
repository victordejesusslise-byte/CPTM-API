"""Árvore de Decisão: menos certeira que o Random Forest, mas mostra regras legíveis.

Uso: python src/arvore_decisao.py <qualidade|tipo> [classe de atenção [recall mínimo]]
  ex.: arvore_decisao.py qualidade critico 0.9   (substitui o modelo salvo da tarefa)
"""
import sys

from sklearn.tree import DecisionTreeClassifier

from comum import treinar

arvore = DecisionTreeClassifier(max_depth=5, min_samples_leaf=5, class_weight="balanced", random_state=0)

if __name__ == "__main__":
    if not 2 <= len(sys.argv) <= 4:
        raise SystemExit(__doc__)
    treinar(arvore, *sys.argv[1:])
