import { bytesDeFotoCompletos, fotoCompleta } from './foto';

/** JPEG mínimo: começo (FFD8), dados comprimidos (FFDA) e, se pedido, o fim (FFD9). */
const jpegMinimo = (comFim = true): number[] => [0xff, 0xd8, 0xff, 0xda, 0x00, 0x02, 0x12, 0x34, ...(comFim ? [0xff, 0xd9] : [])];

// O celular mandou fotos deitadas sem o final do arquivo (2026-12-03): a tela avisa antes de enviar, igual ao servidor.
describe('bytesDeFotoCompletos', () => {
  it('JPEG com o marcador de fim está completo, sem ele está cortado', () => {
    expect(bytesDeFotoCompletos(new Uint8Array(jpegMinimo()))).toBe(true);
    expect(bytesDeFotoCompletos(new Uint8Array(jpegMinimo(false)))).toBe(false);
  });

  it('FF00 e os reinícios FFD0 a FFD7 nos dados não são o fim', () => {
    const cortado = [0xff, 0xd8, 0xff, 0xda, 0x00, 0x02, 0x11, 0xff, 0x00, 0x22, 0xff, 0xd3, 0x33];
    expect(bytesDeFotoCompletos(new Uint8Array(cortado))).toBe(false);
    expect(bytesDeFotoCompletos(new Uint8Array([...cortado, 0xff, 0xd9]))).toBe(true);
  });

  it('a miniatura do Exif, que também termina em FFD9, não engana', () => {
    const exif = [0xff, 0xd8, 0xff, 0xe1, 0x00, 0x0c, 0x45, 0x78, 0x69, 0x66, 0x00, 0x00, 0xff, 0xd8, 0xff, 0xd9];
    const dados = [0xff, 0xda, 0x00, 0x02, 0x12, 0x34];
    expect(bytesDeFotoCompletos(new Uint8Array([...exif, ...dados]))).toBe(false);
    expect(bytesDeFotoCompletos(new Uint8Array([...exif, ...dados, 0xff, 0xd9]))).toBe(true);
  });

  it('lixo depois do fim não faz mal', () => {
    expect(bytesDeFotoCompletos(new Uint8Array([...jpegMinimo(), 0, 0, 0]))).toBe(true);
  });

  it('PNG vai até o bloco IEND', () => {
    const assinatura = [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a];
    const ihdr = [0, 0, 0, 1, 0x49, 0x48, 0x44, 0x52, 0xaa, 0, 0, 0, 0];
    const iend = [0, 0, 0, 0, 0x49, 0x45, 0x4e, 0x44, 0xae, 0x42, 0x60, 0x82];
    expect(bytesDeFotoCompletos(new Uint8Array([...assinatura, ...ihdr, ...iend]))).toBe(true);
    expect(bytesDeFotoCompletos(new Uint8Array([...assinatura, ...ihdr]))).toBe(false);
    expect(bytesDeFotoCompletos(new Uint8Array([...assinatura, ...ihdr, ...iend.slice(0, 8)]))).toBe(false);
  });

  it('vazio, curto demais ou que não é foto não vale', () => {
    expect(bytesDeFotoCompletos(new Uint8Array([]))).toBe(false);
    expect(bytesDeFotoCompletos(new Uint8Array([1, 2, 3]))).toBe(false);
    expect(bytesDeFotoCompletos(new Uint8Array([0xff, 0xd8]))).toBe(false);
  });
});

describe('fotoCompleta', () => {
  it('lê o arquivo escolhido e confere', async () => {
    expect(await fotoCompleta(new Blob([new Uint8Array(jpegMinimo())], { type: 'image/jpeg' }))).toBe(true);
    expect(await fotoCompleta(new Blob([new Uint8Array(jpegMinimo(false))], { type: 'image/jpeg' }))).toBe(false);
  });
});
