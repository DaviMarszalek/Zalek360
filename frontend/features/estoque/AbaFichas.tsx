"use client";
import { useMemo, useState } from "react";
import Link from "next/link";
import { useQuery } from "@tanstack/react-query";
import { Boxes, Search } from "lucide-react";
import { Cartao, Entrada, ErroCarregamento, EstadoVazio, Selecao } from "@/components/ui";
import { estoqueService } from "@/services";
import { erroDaApi } from "@/lib/api";
import { numero } from "./apoio";

/** Aba "Produtos e fichas técnicas": consumo de matéria-prima por unidade de cada produto. A edição fica em Produtos. */
export function AbaFichas() {
  const fichas = useQuery({ queryKey: ["estoque", "fichas"], queryFn: estoqueService.fichas });
  const [busca, setBusca] = useState("");
  const [filtro, setFiltro] = useState<"todos" | "sem" | "com">("todos");
  const itens = useMemo(() => {
    const termo = busca.trim().toLocaleLowerCase("pt-BR");
    return (fichas.data ?? []).filter((p) => (filtro === "todos" || (filtro === "sem" ? !p.temFicha : p.temFicha))
      && `${p.produtoNome} ${p.categoria} ${p.materiais.map((m) => m.materiaPrimaNome).join(" ")}`.toLocaleLowerCase("pt-BR").includes(termo));
  }, [fichas.data, busca, filtro]);
  const semFicha = (fichas.data ?? []).filter((p) => !p.temFicha).length;

  return (
    <Cartao titulo="Produtos e fichas técnicas" semPadding acao={<Link href="/produtos" className="text-[13px] font-medium text-primaria hover:underline">Editar composição em Produtos</Link>}>
      <div className="flex flex-wrap items-center gap-3 border-b border-borda p-4">
        <div className="relative min-w-[230px] flex-1"><Search className="pointer-events-none absolute left-3 top-2.5 h-4 w-4 text-texto-fraco" /><Entrada className="pl-9" placeholder="Buscar produto ou matéria-prima" value={busca} onChange={(e) => setBusca(e.target.value)} aria-label="Buscar produtos e fichas técnicas" /></div>
        <Selecao aria-label="Filtrar fichas técnicas" className="w-auto max-w-full" value={filtro} onChange={(e) => setFiltro(e.target.value as typeof filtro)}>
          <option value="todos">Todos os produtos</option><option value="sem">Sem ficha técnica</option><option value="com">Com ficha técnica</option>
        </Selecao>
        {fichas.data && <p className="text-xs text-texto-fraco"><span className="numero">{semFicha}</span> {semFicha === 1 ? "produto sem ficha técnica" : "produtos sem ficha técnica"}</p>}
      </div>
      {fichas.isError ? <div className="p-4"><ErroCarregamento mensagem={erroDaApi(fichas.error).message} aoTentar={() => fichas.refetch()} /></div>
        : fichas.isLoading ? <div role="status" className="p-8 text-center text-sm text-texto-fraco">Carregando fichas técnicas…</div>
          : itens.length === 0 ? <EstadoVazio icone={<Boxes className="h-5 w-5" />} titulo={fichas.data?.length ? "Nenhum produto neste filtro" : "Nenhum produto cadastrado"}
              descricao="As fichas técnicas definem quanto de cada matéria-prima um produto consome por unidade. Cadastre e edite a composição na tela Produtos." />
            : <div className="overflow-x-auto"><table className="tabela w-full min-w-[720px] text-sm"><thead><tr><th>Produto</th><th>Categoria</th><th>Ficha técnica</th><th>Consumo por unidade</th></tr></thead><tbody>
              {itens.map((p) => <tr key={p.produtoId}>
                <td className="font-medium text-texto">{p.produtoNome}</td>
                <td className="text-texto-suave">{p.categoria}</td>
                <td><span className={`whitespace-nowrap rounded-full px-2 py-1 text-xs ${p.temFicha ? "bg-emerald-50 text-emerald-700" : "bg-amber-50 text-amber-800"}`}>{p.temFicha ? "Configurada" : "Sem ficha técnica"}</span></td>
                <td>{p.materiais.length ? <ul className="space-y-0.5">{p.materiais.map((m) => <li key={m.materiaPrimaId}>{m.materiaPrimaNome} <span className="numero text-texto-fraco">· {numero(m.quantidadePorUnidade)} {m.unidade}</span></li>)}</ul> : <span className="text-texto-fraco">—</span>}</td>
              </tr>)}
            </tbody></table></div>}
    </Cartao>
  );
}
