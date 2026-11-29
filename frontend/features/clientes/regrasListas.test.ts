import { describe, expect, it } from "vitest";
import {
  contatosIniciais, contatoVazio, deVisaoPlana, enderecosIniciais, enderecoVazio, marcarPrincipal, paraEnvio, religarErros, removerItem, visaoPlana,
  type ContatoForm, type EnderecoForm,
} from "./regrasListas";
import type { ClienteDetalhe, ClienteRequisicao } from "@/types/api";

const contato = (nome: string, principal: boolean, extra: Partial<ContatoForm> = {}): ContatoForm => ({ ...contatoVazio(principal), nome, ...extra });
const endereco = (cidade: string, principal: boolean, extra: Partial<EnderecoForm> = {}): EnderecoForm => ({ ...enderecoVazio(principal), cidade, ...extra });

describe("removerItem / marcarPrincipal", () => {
  it("remover o principal promove o próximo", () => {
    const lista = [contato("A", true), contato("B", false), contato("C", false)];
    const r = removerItem(lista, lista[0].chave, contatoVazio);
    expect(r.map((x) => [x.nome, x.principal])).toEqual([["B", true], ["C", false]]);
  });
  it("remover o último, sendo principal, promove o anterior", () => {
    const lista = [endereco("A", false), endereco("B", true)];
    expect(removerItem(lista, lista[1].chave, enderecoVazio).map((x) => [x.cidade, x.principal])).toEqual([["A", true]]);
  });
  it("remover um não principal mantém o principal", () => {
    const lista = [contato("A", true), contato("B", false)];
    expect(removerItem(lista, lista[1].chave, contatoVazio).map((x) => [x.nome, x.principal])).toEqual([["A", true]]);
  });
  it("com um único item, remover limpa e mantém um principal", () => {
    const r = removerItem([contato("A", true, { id: "c1", email: "a@x.test" })], "qualquer", contatoVazio);
    expect(r).toHaveLength(1);
    expect(r[0]).toMatchObject({ id: null, nome: "", email: "", principal: true });
  });
  it("marcar principal desmarca os demais", () => {
    const lista = [contato("A", true), contato("B", false)];
    expect(marcarPrincipal(lista, lista[1].chave).map((x) => x.principal)).toEqual([false, true]);
  });
});

describe("paraEnvio / religarErros", () => {
  it("não envia itens vazios, mantém ids, normaliza e religa os índices", () => {
    const contatos = [contato("", false), contato("Ana", true, { id: "c1", telefone: "(47) 3000-1122", cargo: "Compras" }), contato("Bia", false, { email: "b@x.test" })];
    const enderecos = [endereco("Joinville", true, { id: "e1", cep: "89201-000" }), endereco("", false)];
    const envio = paraEnvio(contatos, enderecos, false);
    expect(envio.contatos).toEqual([
      { id: "c1", nome: "Ana", cargo: "", telefone: "4730001122", whatsApp: "", email: "", principal: true },
      { id: null, nome: "Bia", cargo: "", telefone: "", whatsApp: "", email: "b@x.test", principal: false },
    ]);
    expect(envio.enderecos).toHaveLength(1);
    expect(envio.enderecos[0]).toMatchObject({ id: "e1", cep: "89201000", principal: true, tipo: "Principal" });
    expect(envio.indicesContatos).toEqual([1, 2]);
    expect(religarErros({ "contatos[1].email": ["E-mail inválido."], contatos: ["x"], nome: ["y"] }, envio.indicesContatos, envio.indicesEnderecos))
      .toEqual({ "contatos[2].email": ["E-mail inválido."], contatos: ["x"], nome: ["y"] });
  });
  it("principal vazio não enviado: o primeiro enviado vira principal", () => {
    const envio = paraEnvio([contato("", true), contato("Bia", false, { email: "b@x.test" })], [], true);
    expect(envio.contatos.map((c) => c.principal)).toEqual([true]);
  });
});

describe("listas iniciais e visão plana para a consulta de CNPJ", () => {
  const detalhe = {
    contatos: [
      { id: "c2", nome: "Bia", cargo: null, telefone: null, whatsApp: "47999990000", email: null, principal: false, ordem: 1 },
      { id: "c1", nome: "Ana", cargo: "Compras", telefone: "4730001122", whatsApp: null, email: "a@x.test", principal: true, ordem: 0 },
    ],
    enderecos: [{ id: "e1", tipo: "Entrega", apelido: "Depósito", cep: "89201000", logradouro: "Rua A", numero: "1", complemento: null, bairro: "Centro", cidade: "Joinville", uf: "SC", principal: true, ordem: 0 }],
  } as unknown as ClienteDetalhe;

  it("carrega do detalhe na ordem, com máscaras", () => {
    const c = contatosIniciais(detalhe);
    expect(c.map((x) => [x.id, x.principal, x.telefone, x.whatsApp])).toEqual([["c1", true, "(47) 3000-1122", ""], ["c2", false, "", "(47) 99999-0000"]]);
    expect(enderecosIniciais(detalhe)[0]).toMatchObject({ id: "e1", apelido: "Depósito", cep: "89201-000" });
    expect(contatosIniciais()).toHaveLength(1);
  });

  it("visão plana usa o principal e grava de volta só no principal", () => {
    const contatos = [contato("Bia", false, { telefone: "(47) 99999-0000" }), contato("Ana", true)];
    const enderecos = [endereco("Joinville", false), endereco("", true)];
    const plano = visaoPlana({ nomeRazaoSocial: "X" } as ClienteRequisicao, contatos, enderecos);
    expect(plano).toMatchObject({ contatoNome: "Ana", telefone: "", cidade: "" });
    const r = deVisaoPlana({ ...plano, telefone: "(11) 2385-1939", cidade: "SAO PAULO", uf: "SP" }, contatos, enderecos);
    expect(r.contatos.map((c) => c.telefone)).toEqual(["(47) 99999-0000", "(11) 2385-1939"]);
    expect(r.enderecos.map((e) => [e.cidade, e.uf])).toEqual([["Joinville", ""], ["SAO PAULO", "SP"]]);
  });
});
