"""Random Forest: o modelo da qualidade e do tipo da madeira (na qualidade acertou mais que a Árvore de Decisão).

Uso: python src/random_forest.py <qualidade|tipo> [classe de atenção [recall mínimo]]
  ex.: random_forest.py qualidade critico 0.9
"""
import sys

from sklearn.ensemble import RandomForestClassifier

from comum import treinar

floresta = RandomForestClassifier(n_estimators=300, class_weight="balanced", random_state=0)

if __name__ == "__main__":
    if not 2 <= len(sys.argv) <= 4:
        raise SystemExit(__doc__)
    treinar(floresta, *sys.argv[1:])
