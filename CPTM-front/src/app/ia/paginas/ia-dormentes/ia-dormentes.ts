import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, DestroyRef, ElementRef, OnInit, computed, inject, input, signal, viewChild } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { firstValueFrom, of } from 'rxjs';
import { CartoesNoCelular } from '../../../compartilhado/componentes/tabela/cartoes';
import { FORMULARIO } from '../../../compartilhado/ui';
import { fotoCompleta } from '../../../compartilhado/utilitarios/foto';
import { mensagemDeErro } from '../../../compartilhado/utilitarios/formato';
import { NO_APP } from '../../../nucleo/ao-vivo/trabalho-da-noite';
import { valorDe } from '../../../compartilhado/utilitarios/recurso';
import { Pecas } from '../../../pecas/servicos/pecas';
import { AnaliseIaDormenteDto, AnaliseIaDto, Ia, NOMES_QUALIDADE, OrigemAnaliseIa, corDoDormente } from '../../servicos/ia';

type Aba = 'analisar' | 'feitas';
/** De quanto em quanto tempo a tela pergunta de novo por uma análise em processamento. */
const PERGUNTA_DE_NOVO_MS = 5_000;
/** O aviso quando o arquivo da foto veio sem o final (o servidor confere de novo e diz o mesmo). */
const FOTO_CORTADA = 'A foto chegou cortada (faltou parte do arquivo). Escolha a foto de novo ou tire outra.';

/**
 * Campo → IA dos dormentes (técnico, operador da via e supervisor): manda uma foto (câmera, arquivo ou exemplo) à IA pela nossa API e mostra
 * cada dormente achado, com a caixa na cor do prever.py (vermelho crítico, amarelo revisar, verde o resto). A IA sugere, a pessoa decide.
 * Em processamento (IA fora do ar), a tela pergunta de novo a cada 5 s; a aba "Análises feitas" mostra as últimas 20.
 */
@Component({
  selector: 'app-ia-dormentes',
  // CartoesNoCelular: no celular a tabela das análises feitas vira cartões, como nas outras telas do app.
  imports: [FormsModule, RouterLink, DatePipe, DecimalPipe, FORMULARIO, CartoesNoCelular],
  templateUrl: './ia-dormentes.html',
  styleUrl: './ia-dormentes.scss',
})
export class IaDormentes implements OnInit {
  readonly aba = input<Aba>('analisar');
  /** ?analise= vindo do "Abrir" das análises feitas: o número da análise a mostrar já na aba Analisar. */
  readonly analiseAberta = input<string | undefined>(undefined, { alias: 'analise' });
  private readonly ia = inject(Ia);
  private readonly pecas = inject(Pecas);
  private readonly destruir = inject(DestroyRef);
  /** Rodando no app Android (Capacitor)? */
  private readonly noApp = inject(NO_APP);
  private readonly video = viewChild<ElementRef<HTMLVideoElement>>('video');
  private readonly arquivo = viewChild<ElementRef<HTMLInputElement>>('arquivo');
  private readonly camera = viewChild<ElementRef<HTMLInputElement>>('camera');

  protected readonly nomes = NOMES_QUALIDADE;
  protected readonly cor = corDoDormente;
  protected readonly noAr = rxResource({ stream: () => this.ia.noAr() });
  protected readonly exemplos = rxResource({ stream: () => this.ia.exemplos() });
  protected readonly feitas = rxResource({ params: () => this.aba(), stream: ({ params }) => (params === 'feitas' ? this.ia.ultimas() : of([])) });
  /** As miniaturas das fotos de exemplo (vêm com o token, por isso como endereço local do navegador). */
  protected readonly miniaturas = signal<Record<string, string>>({});
  protected readonly codigoPeca = signal('');
  protected readonly analise = signal<AnaliseIaDto | null>(null);
  /** A foto que a IA leu, como endereço local do navegador; as caixas são desenhadas por cima dela. */
  protected readonly fotoUrl = signal<string | null>(null);
  /** A foto terminou de carregar: só então o tamanho dela é conhecido e as caixas podem ser desenhadas. */
  protected readonly fotoPronta = signal(false);
  protected readonly enviando = signal(false);
  protected readonly erro = signal<string | null>(null);
  /** A câmera ao vivo (webcam no computador); no celular sem https, o botão abre a câmera do próprio aparelho. */
  protected readonly filmando = signal(false);
  private fluxo: MediaStream | null = null;
  private pergunta: ReturnType<typeof setInterval> | null = null;

  protected readonly paraRevisar = computed(() => this.analise()?.dormentes.filter((d) => this.cor(d) !== 'ok').length ?? 0);

  ngOnInit(): void {
    // Ao sair da tela: desliga a câmera, para de perguntar e libera as fotos da memória.
    this.destruir.onDestroy(() => {
      this.fecharCamera();
      this.pararDePerguntar();
      this.trocarFoto(null);
      Object.values(this.miniaturas()).forEach((u) => URL.revokeObjectURL(u));
    });
    this.carregarMiniaturas();
    // Veio do "Abrir" das análises feitas: busca a análise e mostra com a foto guardada (a tela nova nasce vazia, por isso o número vai no endereço).
    const id = Number(this.analiseAberta());
    if (id) this.ia.buscar(id).subscribe({ next: (a) => this.mostrar(a, true), error: (e) => this.erro.set(mensagemDeErro(e)) });
  }

  /**
   * Tirar foto: no app Android, a câmera do celular direto (como na placa do feixe); no navegador, a câmera ao vivo
   * quando ele deixa (https ou localhost); senão, a câmera do aparelho pelo arquivo.
   */
  protected async tirarFoto(): Promise<void> {
    if (this.noApp || !globalThis.isSecureContext || !navigator.mediaDevices?.getUserMedia) return this.camera()?.nativeElement.click();
    try {
      this.fluxo = await navigator.mediaDevices.getUserMedia({ video: { facingMode: 'environment' }, audio: false });
      this.filmando.set(true);
      // O vídeo só existe depois que a tela redesenha.
      queueMicrotask(() => { const v = this.video()?.nativeElement; if (v) { v.srcObject = this.fluxo; void v.play(); } });
    } catch {
      this.camera()?.nativeElement.click();
    }
  }

  /** Captura o quadro do vídeo, fecha a câmera e manda à IA. */
  protected capturar(): void {
    const v = this.video()?.nativeElement;
    if (!v?.videoWidth) return;
    const tela = document.createElement('canvas');
    tela.width = v.videoWidth;
    tela.height = v.videoHeight;
    tela.getContext('2d')!.drawImage(v, 0, 0);
    tela.toBlob((foto) => { this.fecharCamera(); if (foto) void this.enviar(foto, 'camera.jpg', 'Camera'); }, 'image/jpeg', 0.9);
  }

  protected fecharCamera(): void {
    this.fluxo?.getTracks().forEach((t) => t.stop());
    this.fluxo = null;
    this.filmando.set(false);
  }

  protected escolherArquivo(): void { this.arquivo()?.nativeElement.click(); }

  protected escolhido(e: Event, origem: OrigemAnaliseIa): void {
    const entrada = e.target as HTMLInputElement;
    const foto = entrada.files?.[0];
    entrada.value = '';
    if (foto) void this.enviar(foto, foto.name, origem);
  }

  protected usarExemplo(nome: string): void {
    this.ia.exemplo(nome).subscribe({ next: (foto) => void this.enviar(foto, nome, 'Exemplo'), error: (e) => this.erro.set(mensagemDeErro(e)) });
  }

  /**
   * Manda a foto: antes confere se ela está inteira (o celular mandou fotos deitadas cortadas) e, com o código da peça, busca o id;
   * a resposta já vem concluída ou em processamento.
   */
  protected async enviar(foto: Blob, nome: string, origem: OrigemAnaliseIa): Promise<void> {
    this.erro.set(null);
    this.pararDePerguntar();
    // Foto cortada nem sobe: o aviso aparece na hora, dizendo o que aconteceu.
    const inteira = await fotoCompleta(foto).catch(() => null);
    if (inteira === null) return this.erro.set('Não consegui abrir a foto escolhida. Escolha de novo ou tire outra.');
    if (!inteira) return this.erro.set(FOTO_CORTADA);
    this.enviando.set(true);
    const codigo = this.codigoPeca().trim();
    let idDormente: number | null = null;
    if (codigo) {
      try {
        idDormente = (await firstValueFrom(this.pecas.porCodigo(codigo))).id;
      } catch {
        this.enviando.set(false);
        return this.erro.set(`Não achei a peça "${codigo}". Confira o código ou deixe o campo vazio.`);
      }
    }
    try {
      this.mostrar(await firstValueFrom(this.ia.analisar(foto, nome, origem, idDormente)), true);
    } catch (e) {
      this.enviando.set(false);
      this.erro.set(mensagemDeErro(e));
    }
  }

  /** "Ler de novo": volta para a fila e já tenta (para a foto que saiu da fila depois de 3 erros da IA). */
  protected lerDeNovo(a: AnaliseIaDto): void {
    this.enviando.set(true);
    this.ia.lerDeNovo(a.id).subscribe({ next: (n) => this.mostrar(n, false), error: (e) => { this.enviando.set(false); this.erro.set(mensagemDeErro(e)); } });
  }

  /** Mostra a análise e a foto guardada; em processamento e na fila, pergunta de novo a cada 5 s até concluir. */
  private mostrar(a: AnaliseIaDto, trocarFoto: boolean): void {
    this.enviando.set(false);
    this.analise.set(a);
    if (trocarFoto) this.ia.foto(a.id).subscribe({ next: (f) => this.trocarFoto(URL.createObjectURL(f)), error: () => this.trocarFoto(null) });
    this.pararDePerguntar();
    if (a.situacao === 'EmProcessamento' && a.naFila)
      this.pergunta = setInterval(() => this.ia.buscar(a.id).subscribe((n) => { if (n.situacao === 'Concluida' || !n.naFila) this.mostrar(n, false); else this.analise.set(n); }), PERGUNTA_DE_NOVO_MS);
  }

  private pararDePerguntar(): void {
    if (this.pergunta) clearInterval(this.pergunta);
    this.pergunta = null;
  }

  private trocarFoto(url: string | null): void {
    const antiga = this.fotoUrl();
    if (antiga) URL.revokeObjectURL(antiga);
    this.fotoPronta.set(false);
    this.fotoUrl.set(url);
  }

  private carregarMiniaturas(): void {
    this.ia.exemplos().subscribe((nomes) => nomes.forEach((n) => this.ia.exemplo(n).subscribe((f) =>
      this.miniaturas.update((m) => ({ ...m, [n]: URL.createObjectURL(f) })))));
  }

  /** A caixa em % da foto: as coordenadas são da foto guardada, a mesma que a tela mostra. */
  protected posicao(d: AnaliseIaDormenteDto, foto: HTMLImageElement): Record<string, string> {
    const w = foto.naturalWidth || 1, h = foto.naturalHeight || 1;
    return { left: `${(d.x / w) * 100}%`, top: `${(d.y / h) * 100}%`, width: `${(d.largura / w) * 100}%`, height: `${(d.altura / h) * 100}%` };
  }

  /** "2 dormentes", "1 dormente", "nenhum dormente". */
  protected contagem(a: AnaliseIaDto): string {
    const n = a.dormentes.length;
    return n === 0 ? 'nenhum dormente' : n === 1 ? '1 dormente' : `${n} dormentes`;
  }

  protected readonly listaFeitas = computed(() => valorDe(this.feitas) ?? []);
  protected readonly nomesExemplos = computed(() => valorDe(this.exemplos) ?? []);
}
