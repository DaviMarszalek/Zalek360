"use client";
import { useRef, useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { ImagePlus, RefreshCw, Trash2 } from "lucide-react";
import { Aviso, Botao, Campo, Carregando, Cartao, Entrada, ErroCarregamento, Selecao } from "@/components/ui";
import { useToast } from "@/components/ui/toast";
import { UFS } from "@/features/clientes/consultaCnpj";
import { anexosService, configuracoesService } from "@/services";
import { erroCampo, erroDaApi } from "@/lib/api";
import { dataHora, documento, mascaraCep, mascaraDocumento, mascaraTelefone, somenteDigitos, telefone } from "@/utils/formatos";
import type { Anexo, DadosEmpresa, DadosEmpresaRequisicao, ErroApi } from "@/types/api";

type CampoTexto = "nomeFantasia" | "razaoSocial" | "cnpj" | "inscricaoEstadual" | "cep" | "logradouro" | "numero" | "complemento"
  | "bairro" | "cidade" | "uf" | "telefone" | "whatsApp" | "email" | "site";
type Formulario = Record<CampoTexto, string>;

const camposEndereco: CampoTexto[] = ["cep", "logradouro", "numero", "complemento", "bairro", "cidade", "uf"];

/** Valores do banco para o formulário, já mascarados como no cadastro de cliente. */
export function formularioDe(d: DadosEmpresa): Formulario {
  return {
    nomeFantasia: d.nomeFantasia ?? "", razaoSocial: d.razaoSocial ?? "", cnpj: d.cnpj ? mascaraDocumento(d.cnpj, "PessoaJuridica") : "",
    inscricaoEstadual: d.inscricaoEstadual ?? "", cep: d.cep ? mascaraCep(d.cep) : "", logradouro: d.logradouro ?? "", numero: d.numero ?? "",
    complemento: d.complemento ?? "", bairro: d.bairro ?? "", cidade: d.cidade ?? "", uf: d.uf ?? "",
    telefone: d.telefone ? mascaraTelefone(d.telefone) : "", whatsApp: d.whatsApp ? mascaraTelefone(d.whatsApp) : "", email: d.email ?? "", site: d.site ?? "",
  };
}

/** Requisição do PUT: campos vazios viram nulos; documentos e telefones só com dígitos (como no cadastro de cliente). */
export function requisicaoDe(f: Formulario, logoAnexoId: string | null, versao: number): DadosEmpresaRequisicao {
  const texto = (v: string) => v.trim() || null;
  const digitos = (v: string) => somenteDigitos(v) || texto(v);
  return {
    nomeFantasia: texto(f.nomeFantasia), razaoSocial: texto(f.razaoSocial), cnpj: digitos(f.cnpj), inscricaoEstadual: texto(f.inscricaoEstadual),
    cep: digitos(f.cep), logradouro: texto(f.logradouro), numero: texto(f.numero), complemento: texto(f.complemento), bairro: texto(f.bairro),
    cidade: texto(f.cidade), uf: texto(f.uf), telefone: digitos(f.telefone), whatsApp: digitos(f.whatsApp), email: texto(f.email), site: texto(f.site),
    logoAnexoId, versao,
  };
}

/**
 * Valor usado hoje (PDF e proposta) quando o campo não está gravado no banco: vem da configuração do servidor.
 * Só aparece para campos vazios no banco; o endereço é um bloco (ver `usadoHojeEndereco`).
 */
export function usadoHoje(d: DadosEmpresa, campo: CampoTexto): string | null {
  if (d[campo]) return null;
  const e = d.efetivo;
  switch (campo) {
    case "nomeFantasia": return e.nomeFantasia || null;
    case "razaoSocial": return e.razaoSocial;
    case "cnpj": return e.cnpj ? documento(e.cnpj) : null;
    case "telefone": return e.telefone ? telefone(e.telefone) : null;
    case "whatsApp": return e.whatsApp ? telefone(e.whatsApp) : null;
    case "email": return e.email;
    case "site": return e.site;
    default: return null;
  }
}

/** Mesmos formatos e limite que a API aceita para o logo (PNG ou JPG de até 2 MB). */
export const TAMANHO_MAXIMO_LOGO = 2 * 1024 * 1024;
const MENSAGEM_LOGO = "Envie o logo como imagem PNG ou JPG de até 2 MB.";
export function validarLogo(arquivo: { name: string; type: string; size: number }): string | null {
  const extensaoValida = /\.(png|jpe?g)$/i.test(arquivo.name);
  const tipoValido = !arquivo.type || arquivo.type === "image/png" || arquivo.type === "image/jpeg";
  return extensaoValida && tipoValido && arquivo.size <= TAMANHO_MAXIMO_LOGO ? null : MENSAGEM_LOGO;
}

export function usadoHojeEndereco(d: DadosEmpresa): string | null {
  return camposEndereco.some((c) => d[c]) ? null : d.efetivo.endereco;
}

export function DadosEmpresaFormulario() {
  const q = useQuery({ queryKey: ["configuracoes", "empresa"], queryFn: configuracoesService.dadosEmpresa });
  if (q.isError) return <ErroCarregamento mensagem={erroDaApi(q.error).message} aoTentar={() => q.refetch()} />;
  if (!q.data) return <Carregando texto="Carregando os dados da empresa…" />;
  // A versão muda a cada salvamento (e ao recarregar após conflito): o formulário recomeça com os dados do banco.
  return <FormularioEmpresa key={q.data.versao} dados={q.data} aoRecarregar={() => q.refetch()} recarregando={q.isFetching} />;
}

function FormularioEmpresa({ dados, aoRecarregar, recarregando }: { dados: DadosEmpresa; aoRecarregar: () => void; recarregando: boolean }) {
  const qc = useQueryClient();
  const toast = useToast();
  const [f, setF] = useState<Formulario>(() => formularioDe(dados));
  const [logo, setLogo] = useState<Anexo | null>(dados.logo);
  const [enviandoLogo, setEnviandoLogo] = useState(false);
  const [erroLogo, setErroLogo] = useState<string | null>(null);
  const [erro, setErro] = useState<ErroApi | null>(null);
  const arquivo = useRef<HTMLInputElement>(null);
  const set = (campo: CampoTexto, valor: string) => setF((v) => ({ ...v, [campo]: valor }));
  const e = (campo: string) => erroCampo(erro, campo);
  const conflito = erro?.code === "CONFLITO_CONCORRENCIA";

  /** Um upload ainda não salvo é descartado ao trocar ou remover (o salvo só é liberado pela API ao gravar). */
  function descartarUploadNaoSalvo() {
    if (logo && logo.id !== dados.logoAnexoId) void anexosService.remover(logo.id).catch(() => undefined);
  }
  async function enviarLogo(selecionado: File | undefined) {
    if (!selecionado) return;
    setErroLogo(null);
    // Conferência antes do envio (a API valida de novo ao salvar): evita subir um arquivo que será recusado.
    const invalido = validarLogo(selecionado);
    if (invalido) { setErroLogo(invalido); if (arquivo.current) arquivo.current.value = ""; return; }
    setEnviandoLogo(true);
    try {
      const anexo = await anexosService.enviar(selecionado);
      descartarUploadNaoSalvo();
      setLogo(anexo);
    } catch (err) { setErroLogo(erroDaApi(err).message); }
    finally { setEnviandoLogo(false); if (arquivo.current) arquivo.current.value = ""; }
  }

  const salvar = useMutation({
    mutationFn: () => configuracoesService.salvarDadosEmpresa(requisicaoDe(f, logo?.id ?? null, dados.versao)),
    onMutate: () => setErro(null),
    onError: (err) => setErro(erroDaApi(err)),
    onSuccess: async (salvo) => {
      qc.setQueryData(["configuracoes", "empresa"], salvo);
      await qc.invalidateQueries({ queryKey: ["empresa"] });
      toast("sucesso", "Dados da empresa salvos.");
    },
  });

  const entrada = (campo: CampoTexto, rotulo: string, props: React.InputHTMLAttributes<HTMLInputElement> & { mascara?: (v: string) => string; className?: string } = {}) => {
    const { mascara, className, ...resto } = props;
    const dica = usadoHoje(dados, campo);
    return <Campo rotulo={rotulo} htmlFor={`empresa-${campo}`} erro={e(campo)} className={className}
      ajuda={dica ? <>Usado hoje: <span className="font-medium text-texto-suave">{dica}</span> (configuração do servidor)</> : undefined}>
      <Entrada id={`empresa-${campo}`} value={f[campo]} invalido={!!e(campo)} placeholder={dica ?? undefined} {...resto}
        onChange={(ev) => set(campo, mascara ? mascara(ev.target.value) : ev.target.value)} />
    </Campo>;
  };
  const enderecoServidor = usadoHojeEndereco(dados);

  return <form className="space-y-5" aria-label="Dados da empresa" onSubmit={(ev) => { ev.preventDefault(); salvar.mutate(); }}>
    <Aviso tipo="info">Estes dados aparecem no PDF e nas propostas. Campos em branco usam a configuração do servidor, quando existir.
      {dados.atualizadoEm ? <> Última atualização em <span className="numero">{dataHora(dados.atualizadoEm)}</span>{dados.atualizadoPor && <> por {dados.atualizadoPor}</>}.</> : " Os dados ainda não foram salvos aqui."}</Aviso>
    {erro && (conflito
      ? <Aviso tipo="erro" titulo="Os dados da empresa foram alterados por outra pessoa." acao={<Botao tamanho="sm" variante="secundaria" icone={<RefreshCw className="h-4 w-4" />} carregando={recarregando} onClick={aoRecarregar}>Recarregar</Botao>}>
          Recarregue para ver a versão atual. As alterações feitas aqui serão descartadas.</Aviso>
      : <Aviso tipo="erro">{erro.message}</Aviso>)}

    <Cartao titulo="Identificação">
      <div className="grid gap-4 sm:grid-cols-2">
        {entrada("nomeFantasia", "Nome fantasia", { maxLength: 100 })}
        {entrada("razaoSocial", "Razão social", { maxLength: 150 })}
        {entrada("cnpj", "CNPJ", { inputMode: "numeric", mascara: (v) => mascaraDocumento(v, "PessoaJuridica") })}
        {entrada("inscricaoEstadual", "Inscrição estadual", { maxLength: 20 })}
      </div>
    </Cartao>

    <Cartao titulo="Logo">
      <div className="flex flex-wrap items-center gap-4">
        <div className="flex h-20 w-40 shrink-0 items-center justify-center rounded-md border border-borda bg-white p-2">
          {logo ? <img src={anexosService.url(logo.id, true)} alt="Prévia do logo da empresa" className="max-h-full max-w-full object-contain" />
            : <span className="text-xs text-texto-fraco">Sem logo</span>}
        </div>
        <div className="min-w-0 space-y-2">
          <input ref={arquivo} id="empresa-logo" type="file" accept="image/png,image/jpeg" className="sr-only" tabIndex={-1} aria-label="Arquivo do logo" aria-describedby="empresa-logo-ajuda"
            onChange={(ev) => void enviarLogo(ev.target.files?.[0])} />
          <div className="flex flex-wrap gap-2">
            <Botao variante="secundaria" tamanho="sm" icone={<ImagePlus className="h-4 w-4" />} carregando={enviandoLogo} onClick={() => arquivo.current?.click()}>{logo ? "Trocar logo" : "Enviar logo"}</Botao>
            {logo && <Botao variante="fantasma" tamanho="sm" icone={<Trash2 className="h-4 w-4" />} disabled={enviandoLogo} onClick={() => { descartarUploadNaoSalvo(); setLogo(null); }}>Remover logo</Botao>}
          </div>
          <p id="empresa-logo-ajuda" className="text-xs text-texto-fraco">{logo ? logo.nome : "Imagem PNG ou JPG de até 2 MB."} A troca vale ao salvar os dados.</p>
          {(erroLogo || e("logoAnexoId")) && <p role="alert" className="text-xs text-red-600">{erroLogo || e("logoAnexoId")}</p>}
        </div>
      </div>
    </Cartao>

    <Cartao titulo="Contato">
      <div className="grid gap-4 sm:grid-cols-2">
        {entrada("telefone", "Telefone", { inputMode: "tel", mascara: mascaraTelefone })}
        {entrada("whatsApp", "WhatsApp", { inputMode: "tel", mascara: mascaraTelefone })}
        {entrada("email", "E-mail", { type: "email", maxLength: 150 })}
        {entrada("site", "Site", { maxLength: 150 })}
      </div>
    </Cartao>

    <Cartao titulo="Endereço">
      {enderecoServidor && <p className="mb-4 text-xs text-texto-fraco">Usado hoje: <span className="font-medium text-texto-suave">{enderecoServidor}</span> (configuração do servidor)</p>}
      <div className="grid gap-4 sm:grid-cols-6">
        {entrada("cep", "CEP", { inputMode: "numeric", mascara: mascaraCep, className: "sm:col-span-2" })}
        {entrada("logradouro", "Logradouro", { maxLength: 150, className: "sm:col-span-4" })}
        {entrada("numero", "Número", { maxLength: 20, className: "sm:col-span-2" })}
        {entrada("complemento", "Complemento", { maxLength: 100, className: "sm:col-span-4" })}
        {entrada("bairro", "Bairro", { maxLength: 100, className: "sm:col-span-2" })}
        {entrada("cidade", "Cidade", { maxLength: 100, className: "sm:col-span-3" })}
        <Campo rotulo="UF" htmlFor="empresa-uf" erro={e("uf")} className="sm:col-span-1">
          <Selecao id="empresa-uf" value={f.uf} invalido={!!e("uf")} onChange={(ev) => set("uf", ev.target.value)}><option value="">—</option>{UFS.map((u) => <option key={u}>{u}</option>)}</Selecao>
        </Campo>
      </div>
    </Cartao>

    <div className="flex justify-end"><Botao type="submit" carregando={salvar.isPending} disabled={enviandoLogo || conflito}>Salvar dados da empresa</Botao></div>
  </form>;
}
