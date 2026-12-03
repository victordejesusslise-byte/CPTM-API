import { corDoDormente } from './ia';

// A cor da caixa segue o prever.py da IA (Victor, 2026-12-03): vermelho o crítico, amarelo o que é para revisar, verde o resto.
describe('corDoDormente', () => {
  it('crítico é vermelho, mesmo sem motivo para revisar', () => {
    expect(corDoDormente({ qualidade: 'Critico', revisar: [] })).toBe('critico');
  });
  it('com motivo para revisar é amarelo', () => {
    expect(corDoDormente({ qualidade: 'Bom', revisar: ['qualidade incerta'] })).toBe('revisar');
  });
  it('o resto é verde', () => {
    expect(corDoDormente({ qualidade: 'Ruim', revisar: [] })).toBe('ok');
  });
});
