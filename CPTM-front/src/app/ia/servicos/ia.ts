import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, catchError, from, map, of, switchMap, timeout } from 'rxjs';
import { ambiente } from '../../../environments/ambiente';
import { reduzirFoto } from '../../nucleo/fila/guardado';

/** Quanto a tela espera a API: ela espera a IA até 20 s; passou disso, a foto já volta "em processamento". */
export const ESPERA_DA_IA_MS = 45_000;

/** Em processamento (IA fora do ar, lenta ou com erro) ou concluída. Não existe "falhou" (Victor, 2026-12-03). */
export type SituacaoAnaliseIa = 'EmProcessamento' | 'Concluida';
/** De onde veio a foto. */
export type OrigemAnaliseIa = 'Camera' | 'Arquivo' | 'Exemplo';
/** A qualidade que a IA sugere. */
export type QualidadeDormenteIa = 'Bom' | 'Razoavel' | 'Ruim' | 'Critico' | 'NaoAvaliavel' | 'NaoMadeira';

/** Um dormente achado: a caixa em pixels da foto guardada, a qualidade e os motivos para revisar. */
export interface AnaliseIaDormenteDto {
  numero: number; x: number; y: number; largura: number; altura: number;
  confiancaDeteccao: number; qualidade: QualidadeDormenteIa; confiancaQualidade: number; cortado: boolean; revisar: string[];
}
/** Uma análise da IA (→ ANALISE_IA) com os dormentes achados. */
export interface AnaliseIaDto {
  id: number; situacao: SituacaoAnaliseIa; motivo: string | null; naFila: boolean; origem: OrigemAnaliseIa; idDormente: number | null;
  tentativas: number; fotoLegivel: boolean | null; versaoDetector: string | null; versaoQualidade: string | null;
  dataPedido: string; dataResposta: string | null; tempoMs: number | null; dormentes: AnaliseIaDormenteDto[];
}

/** O nome que a tela mostra para cada qualidade. */
export const NOMES_QUALIDADE: Record<QualidadeDormenteIa, string> = {
  Bom: 'Bom', Razoavel: 'Razoável', Ruim: 'Ruim', Critico: 'Crítico', NaoAvaliavel: 'Não avaliável', NaoMadeira: 'Não é madeira',
};

/** A cor da caixa como o prever.py da IA (Victor, 2026-12-03): vermelho o crítico, amarelo o que é para revisar, verde o resto. */
export function corDoDormente(d: Pick<AnaliseIaDormenteDto, 'qualidade' | 'revisar'>): 'critico' | 'revisar' | 'ok' {
  if (d.qualidade === 'Critico') return 'critico';
  return d.revisar.length ? 'revisar' : 'ok';
}

/**
 * /api/ia (técnico, operador da via e supervisor): manda a foto à IA dos dormentes pela nossa API, o resultado, o histórico e as fotos de exemplo.
 * A tela nunca fala com a IA direto: a API grava o pedido e conversa com o container dela.
 */
@Injectable({ providedIn: 'root' })
export class Ia {
  private readonly http = inject(HttpClient);
  private readonly url = `${ambiente.api}/ia`;

  analisar(foto: Blob, nome: string, origem: OrigemAnaliseIa, idDormente: number | null): Observable<AnaliseIaDto> {
    // A foto sobe reduzida (lado maior de 1600 px), como no OCR: a de 12 MP do celular demora para subir e para a IA ler.
    return from(reduzirFoto(foto)).pipe(
      switchMap((menor) => {
        const corpo = new FormData();
        corpo.append('foto', menor, menor === foto ? nome : 'foto.jpg');
        corpo.append('origem', origem);
        if (idDormente) corpo.append('idDormente', String(idDormente));
        return this.http.post<AnaliseIaDto>(`${this.url}/analises`, corpo);
      }),
      timeout(ESPERA_DA_IA_MS),
    );
  }
  buscar(id: number): Observable<AnaliseIaDto> { return this.http.get<AnaliseIaDto>(`${this.url}/analises/${id}`); }
  ultimas(): Observable<AnaliseIaDto[]> { return this.http.get<AnaliseIaDto[]>(`${this.url}/analises`); }
  lerDeNovo(id: number): Observable<AnaliseIaDto> {
    return this.http.post<AnaliseIaDto>(`${this.url}/analises/${id}/ler-de-novo`, null).pipe(timeout(ESPERA_DA_IA_MS));
  }
  /** A foto guardada da análise (a mesma que a IA leu: as caixas batem com ela). Vem com o token, por isso como Blob. */
  foto(id: number): Observable<Blob> { return this.http.get(`${this.url}/analises/${id}/foto`, { responseType: 'blob' }); }
  exemplos(): Observable<string[]> { return this.http.get<string[]>(`${this.url}/exemplos`); }
  exemplo(nome: string): Observable<Blob> { return this.http.get(`${this.url}/exemplos/${encodeURIComponent(nome)}`, { responseType: 'blob' }); }
  /** A IA está no ar? Pela API (/api/ia/saude), que também passa pelo Tailscale no app; sem resposta, fora do ar. */
  noAr(): Observable<boolean> {
    return this.http.get<{ noAr: boolean }>(`${this.url}/saude`).pipe(
      map((r) => r.noAr),
      catchError(() => of(false)),
    );
  }
}
