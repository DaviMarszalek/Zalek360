import { describe, expect, it } from "vitest";
import { descricaoNotaFiscal, errosNotaFiscal, requisicaoNotaFiscal } from "./notaFiscal";
import { filtrosPedidosDaUrl } from "./filtrosUrl";

describe("nota fiscal do pedido", () => {
  it("aceita número e data opcionais e recusa data futura ou número longo, como a API", () => {
    expect(errosNotaFiscal({ numero: "", dataEmissao: "" }, "2026-11-28")).toEqual({});
    expect(errosNotaFiscal({ numero: "1234", dataEmissao: "2026-11-28" }, "2026-11-28")).toEqual({});
    expect(errosNotaFiscal({ numero: "1".repeat(21), dataEmissao: "2026-11-29" }, "2026-11-28"))
      .toEqual({ numero: "Use no máximo 20 caracteres.", dataEmissao: "Informe uma data até hoje." });
  });

  it("envia nulos para campos vazios e apara o número", () => {
    expect(requisicaoNotaFiscal({ numero: "  ", dataEmissao: "" })).toEqual({ numeroNotaFiscal: null, dataEmissaoNotaFiscal: null });
    expect(requisicaoNotaFiscal({ numero: " 987 ", dataEmissao: "2026-11-27" })).toEqual({ numeroNotaFiscal: "987", dataEmissaoNotaFiscal: "2026-11-27" });
  });

  it("descreve a NF como o histórico", () => {
    expect(descricaoNotaFiscal("123", "2026-11-27")).toBe("NF 123 emitida em 27/11/2026");
    expect(descricaoNotaFiscal("123", null)).toBe("NF 123 emitida");
    expect(descricaoNotaFiscal(null, "2026-11-27")).toBe("Nota fiscal emitida em 27/11/2026");
    expect(descricaoNotaFiscal()).toBe("Nota fiscal emitida");
  });
});

describe("filtros da lista de pedidos pela URL", () => {
  it("sem parâmetros (menu Pedidos) volta ao padrão", () => {
    expect(filtrosPedidosDaUrl(new URLSearchParams())).toEqual({ status: "", periodo: "30", clienteId: "", dataReferencia: "Criacao", de: "", ate: "", comPendencia: false });
  });

  it("lê os links do dashboard e ignora status desconhecido", () => {
    expect(filtrosPedidosDaUrl(new URLSearchParams("comPendencia=true&periodo=todos"))).toMatchObject({ comPendencia: true, periodo: "todos" });
    expect(filtrosPedidosDaUrl(new URLSearchParams("comPendencia=true"))).toMatchObject({ comPendencia: true, periodo: "todos" });
    expect(filtrosPedidosDaUrl(new URLSearchParams("status=NotaFiscalEmitida"))).toMatchObject({ status: "NotaFiscalEmitida", periodo: "todos" });
    expect(filtrosPedidosDaUrl(new URLSearchParams("status=Inexistente"))).toMatchObject({ status: "", periodo: "30" });
    expect(filtrosPedidosDaUrl(new URLSearchParams("status=Entregue&periodo=personalizado&dataReferencia=Entrega&de=2026-11-01&ate=2026-11-30")))
      .toEqual({ status: "Entregue", periodo: "personalizado", clienteId: "", dataReferencia: "Entrega", de: "2026-11-01", ate: "2026-11-30", comPendencia: false });
  });
});
