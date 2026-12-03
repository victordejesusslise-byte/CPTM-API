/**
 * Confere se a foto chegou inteira, sem decodificar a imagem: JPEG precisa chegar ao marcador de fim (FFD9); PNG, ao bloco IEND.
 * O formato vem do conteúdo, não do nome. Motivo (2026-12-03): fotos deitadas chegaram do celular sem o final do arquivo, e a
 * IA respondia "não conseguiu ler"; assim a tela avisa antes de enviar. É a mesma regra do FotoHelper do back, que confere de novo.
 */
const ASSINATURA_PNG = [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a];

/** O arquivo escolhido está completo? (lê os bytes dele: foto de até uns 10 MB, sem peso). */
export async function fotoCompleta(foto: Blob): Promise<boolean> {
  return bytesDeFotoCompletos(new Uint8Array(await lerBytes(foto)));
}

/** Verdadeiro se é um JPEG ou PNG que vai até o fim; falso se está cortado ou se não é nenhum dos dois. */
export function bytesDeFotoCompletos(b: Uint8Array): boolean {
  if (b.length >= 2 && b[0] === 0xff && b[1] === 0xd8) return jpegCompleto(b);
  if (b.length >= ASSINATURA_PNG.length && ASSINATURA_PNG.every((v, i) => b[i] === v)) return pngCompleto(b);
  return false;
}

/**
 * Anda pelos blocos do JPEG (cada um traz o próprio tamanho, então a miniatura do Exif não confunde) e, nos dados comprimidos,
 * procura o próximo marcador de verdade. Chegou ao FFD9: inteiro. Acabou o arquivo antes: cortado.
 */
function jpegCompleto(b: Uint8Array): boolean {
  let i = 2;
  while (i + 1 < b.length) {
    if (b[i] !== 0xff) return false; // fora do formato
    const marcador = b[i + 1];
    if (marcador === 0xff) { i++; continue; } // byte de enchimento
    if (marcador === 0xd9) return true; // fim da imagem
    // Marcadores sem tamanho: começo, 0x01 e os de reinício (D0 a D7).
    if (marcador === 0xd8 || marcador === 0x01 || (marcador >= 0xd0 && marcador <= 0xd7)) { i += 2; continue; }
    if (i + 3 >= b.length) return false;
    const tamanho = (b[i + 2] << 8) | b[i + 3];
    if (tamanho < 2) return false;
    i += 2 + tamanho; // pula o bloco inteiro
    if (marcador !== 0xda) continue; // só o bloco SOS é seguido de dados comprimidos
    // Dados comprimidos: FF00 é um FF "escapado" e FFD0 a FFD7 são reinícios; qualquer outro marcador encerra os dados.
    while (i + 1 < b.length && !(b[i] === 0xff && b[i + 1] !== 0x00 && b[i + 1] !== 0xff && !(b[i + 1] >= 0xd0 && b[i + 1] <= 0xd7))) i++;
  }
  return false;
}

/** Anda pelos blocos do PNG (tamanho, tipo, dados e CRC) até o IEND; um bloco que passa do fim do arquivo é corte. */
function pngCompleto(b: Uint8Array): boolean {
  let i = ASSINATURA_PNG.length;
  while (i + 12 <= b.length) {
    const tamanho = b[i] * 0x1000000 + (b[i + 1] << 16) + (b[i + 2] << 8) + b[i + 3];
    const fim = i + 12 + tamanho; // tamanho + tipo + dados + CRC
    if (fim > b.length) return false;
    if (b[i + 4] === 0x49 && b[i + 5] === 0x45 && b[i + 6] === 0x4e && b[i + 7] === 0x44) return true; // "IEND"
    i = fim;
  }
  return false;
}

/** Os bytes do arquivo; `arrayBuffer` quando o aparelho tem, senão o FileReader. */
function lerBytes(foto: Blob): Promise<ArrayBuffer> {
  if (typeof foto.arrayBuffer === 'function') return foto.arrayBuffer();
  return new Promise((pronto, falhou) => {
    const leitor = new FileReader();
    leitor.onload = () => pronto(leitor.result as ArrayBuffer);
    leitor.onerror = () => falhou(leitor.error);
    leitor.readAsArrayBuffer(foto);
  });
}
