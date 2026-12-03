# CPTM-ia: a IA dos dormentes no sistema

A IA dos dormentes (ML-dormentes) num container Docker só dela, chamada pela nossa API (CPTM-back). Ela acha cada
dormente de madeira na foto (detector YOLO) e sugere a qualidade de cada um (Random Forest: bom, razoável, ruim, crítico).
**A IA sugere, a pessoa decide.**

Decisão: *IA dos dormentes em Python, num container à parte* (Victor, 2026-12-03). É a única parte do sistema em Python.

## O que tem aqui

| Pasta ou arquivo | O que é |
|---|---|
| `src/` | o código da IA **como veio** do ML-dormentes (branch `pipeline-modelos`), sem nenhuma mudança |
| `modelos/detector/weights/best.pt` | o detector (YOLO) |
| `modelos/qualidade.joblib` · `qualidade.txt` | o classificador de qualidade e o relatório do treino |
| `servidor.py` | a porta HTTP (FastAPI): `GET /hc` e `POST /analisar`; repete o laço do `prever.py` |
| `Dockerfile` · `requirements-docker.txt` | a imagem: Python 3.13, torch CPU, as mesmas versões do ML-dormentes |

## Como conversa com o sistema

```
 site / app ──8045──> back (C#) ──"ia:8045"──> ia (Python)
                        │
                        └──"banco"──> SQL Server (banco único)
```

- Só o back chama a IA, pelo nome `ia` na rede interna do Docker (`Ia__Endereco=http://ia:8045`). A IA não publica porta no PC,
  não chama o back e **não toca no banco**.
- `POST /analisar` (multipart: `pedido`, `foto`) devolve os dormentes com o **mesmo número de pedido** ("qual é qual").
- `GET /hc`: 200 com as versões dos modelos; 503 se algum não carregou.
- IA fora do ar, lenta (mais de 20 s) ou com erro: a análise fica **em processamento**, com o motivo, e o back relê a cada 30 s
  quando o `/hc` volta a dar 200. Não existe "falhou".

## Subir e testar

```
cd CPTM-back
docker compose up -d --build            # banco, back e ia
docker compose ps                        # a ia aparece "healthy" quando os modelos carregaram
docker compose exec ia curl -s localhost:8045/hc
docker compose --profile testes run --rm testes   # inclui os testes de contrato com a IA de verdade
```

Só remontar a IA: `docker compose up -d --build ia`.

## Trocar o modelo

Copie o `best.pt` e o `qualidade.joblib` novos para `modelos/` e remonte (`docker compose up -d --build ia`). O `/hc` e cada
análise passam a mostrar a versão nova. Se o código das características mudar, o `servidor.py` recusa o modelo antigo (como o
`prever.py`). Depois de trocar, gere de novo o `ia-esperado.csv` dos testes (`prever.py` nas 3 fotos de exemplo).

## Licença

O detector usa a Ultralytics (YOLO), AGPL-3.0: uso interno é livre; vender ou distribuir o sistema exige abrir o código ou a
licença comercial. As fotos de exemplo (`CPTM-back/ia-exemplos`) são do dataset Dormente_Detection (Roboflow, CC BY 4.0).
