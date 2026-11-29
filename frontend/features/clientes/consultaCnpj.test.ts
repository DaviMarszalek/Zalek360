import { describe, expect, it } from "vitest";
import { aplicarConsulta, cnpjValido, iePadrao, linhasConsulta } from "./consultaCnpj";
import type { ClienteRequisicao, ConsultaCnpj } from "@/types/api";

const vazio: ClienteRequisicao = {
  tipoPessoa: "PessoaJuridica", documento: "19.131.243/0001-97", nomeRazaoSocial: "", nomeFantasia: "", inscricaoEstadual: "", contatoNome: "",
  contatoCargo: "", telefone: "", whatsApp: "", email: "", cep: "", logradouro: "", numero: "", complemento: "", bairro: "", cidade: "", uf: "",
};
const consulta: ConsultaCnpj = {
  encontrado: true, fonte: "BrasilAPI", razaoSocial: "OPEN KNOWLEDGE BRASIL", nomeFantasia: "REDE PELO CONHECIMENTO LIVRE",
  telefone: "1123851939", email: "contato@example.org",
  endereco: { cep: "01311902", logradouro: "AVENIDA PAULISTA", numero: "37", complemento: null, bairro: "BELA VISTA", cidade: "SÃO PAULO", uf: "SP" },
  inscricoesEstaduais: [], mensagem: null,
};

describe("cnpjValido", () => {
  it.each(["19131243000197", "19.131.243/0001-97", "38.221.907/0001-53"])("aceita %s", (c) => expect(cnpjValido(c)).toBe(true));
  it.each(["19131243000198", "1913124300019", "00000000000000", "", null])("recusa %s", (c) => expect(cnpjValido(c)).toBe(false));
});

describe("iePadrao", () => {
  const ies = [{ numero: "1", uf: "RJ", ativa: true }, { numero: "2", uf: "SP", ativa: false }, { numero: "3", uf: "SP", ativa: true }];
  it("prefere a ativa da UF do endereço", () => expect(iePadrao(ies, "sp")).toBe("3"));
  it("sem UF correspondente, a primeira ativa", () => expect(iePadrao(ies, "MG")).toBe("1"));
  it("nunca pré-seleciona inativa", () => expect(iePadrao([{ numero: "9", uf: "SP", ativa: false }], "SP")).toBeNull());
});

describe("linhasConsulta / aplicarConsulta", () => {
  it("formata valores e aplica só os vazios", () => {
    const f = { ...vazio, nomeRazaoSocial: "Razão digitada", cidade: "Sao Paulo" };
    const linhas = linhasConsulta(f, consulta, null);
    expect(linhas.find((l) => l.campo === "nomeRazaoSocial")?.situacao).toBe("diferente");
    expect(linhas.find((l) => l.campo === "cidade")?.situacao).toBe("igual"); // sem diferenciar acento/caixa
    const { formulario, porAba } = aplicarConsulta(f, linhas, new Set());
    expect(formulario.nomeRazaoSocial).toBe("Razão digitada");
    expect(formulario.cidade).toBe("Sao Paulo");
    expect(formulario).toMatchObject({ nomeFantasia: "REDE PELO CONHECIMENTO LIVRE", telefone: "(11) 2385-1939", cep: "01311-902", uf: "SP" });
    expect(porAba).toEqual({ identificacao: 1, contato: 2, endereco: 5 });
  });

  it("substitui campo preenchido somente com confirmação", () => {
    const f = { ...vazio, nomeRazaoSocial: "Razão digitada" };
    const linhas = linhasConsulta(f, consulta, null);
    expect(aplicarConsulta(f, linhas, new Set(["nomeRazaoSocial"])).formulario.nomeRazaoSocial).toBe("OPEN KNOWLEDGE BRASIL");
  });

  it("descarta valores que o cadastro não aceita", () => {
    const linhas = linhasConsulta(vazio, { ...consulta, telefone: "123", endereco: { ...consulta.endereco!, uf: "EX", cep: "123" } }, "X".repeat(21));
    expect(linhas.map((l) => l.campo)).not.toEqual(expect.arrayContaining(["telefone"]));
    expect(linhas.some((l) => ["telefone", "uf", "cep", "inscricaoEstadual"].includes(l.campo))).toBe(false);
  });
});
