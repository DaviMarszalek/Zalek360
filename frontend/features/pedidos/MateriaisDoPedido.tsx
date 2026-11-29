"use client";
import { useEffect, useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { AlertTriangle, Check, Pencil, Plus, Trash2 } from "lucide-react";
import { Botao, Campo, Cartao, Entrada, ErroCarregamento, Selecao } from "@/components/ui";
import { useToast } from "@/components/ui/toast";
import { useUsuarioAtual } from "@/hooks";
import { erroDaApi } from "@/lib/api";
import { estoqueService } from "@/services";
import { comReferencia } from "@/utils/formatos";
import type { PedidoDetalhe } from "@/types/api";

type Linha = { materiaPrimaId: string; quantidade: number };
const fmt = (n: number) => new Intl.NumberFormat("pt-BR", { maximumFractionDigits: 0 }).format(n);

export function MateriaisDoPedido({ pedido }: { pedido: PedidoDetalhe }) {
  const qc = useQueryClient();
  const toast = useToast();
  const { data: usuario } = useUsuarioAtual();
  const podeAplicarFicha = usuario?.perfil === "Administrador" || usuario?.perfil === "Gestor";
  const [editando, setEditando] = useState(false);
  const [linhas, setLinhas] = useState<Linha[]>([]);
  const [erro, setErro] = useState("");
  const reservas = useQuery({ queryKey: ["pedido", pedido.id, "materiais"], queryFn: () => estoqueService.reservasPedido(pedido.id) });
  const materiais = useQuery({ queryKey: ["estoque", "materias"], queryFn: estoqueService.materias });
  useEffect(() => {
    if (reservas.data) setLinhas(reservas.data.reservas.filter((x) => x.ativa).map((x) => ({ materiaPrimaId: x.materiaPrimaId, quantidade: x.quantidade })));
    if (reservas.data && !reservas.data.podeEditarMateriais) setEditando(false);
  }, [reservas.data]);
  const ativos = (materiais.data ?? []).filter((m) => m.ativo);
  const aplicarFicha = useMutation({
    mutationFn: () => estoqueService.aplicarFichaPedido(pedido.id),
    onSuccess: async (data) => { qc.setQueryData(["pedido", pedido.id, "materiais"], data); await Promise.all([qc.invalidateQueries({ queryKey: ["estoque"] }), qc.invalidateQueries({ queryKey: ["pedido", pedido.id] })]); setErro(""); toast("sucesso", "Consumo padrão da ficha técnica aplicado."); },
    onError: (e) => setErro(erroDaApi(e).message),
  });
  const salvar = useMutation({
    mutationFn: () => estoqueService.atualizarMateriaisPedido(pedido.id, linhas),
    onSuccess: async (data) => {
      qc.setQueryData(["pedido", pedido.id, "materiais"], data);
      await qc.invalidateQueries({ queryKey: ["estoque", "materias"] });
      setEditando(false); setErro(""); toast("sucesso", "Materiais do pedido atualizados.");
    },
    onError: (e) => setErro(erroDaApi(e).message),
  });
  const editavel = podeAplicarFicha && !!reservas.data?.podeEditarMateriais;
  const podeAplicarFichaDoPedido = !!reservas.data?.podeAplicarFicha && podeAplicarFicha;
  const ocupado = salvar.isPending || aplicarFicha.isPending;
  const registros = reservas.data?.reservas ?? [];

  return <Cartao titulo="Materiais deste pedido" acao={editavel && !editando ? <Botao variante="secundaria" tamanho="sm" disabled={ocupado} icone={<Pencil className="h-3.5 w-3.5" />} onClick={() => { setLinhas(registros.filter((x) => x.ativa).map((x) => ({ materiaPrimaId: x.materiaPrimaId, quantidade: x.quantidade }))); setErro(""); setEditando(true); }}>Ajustar consumo</Botao> : undefined}>
    {reservas.isError || materiais.isError ? <ErroCarregamento mensagem={erroDaApi(reservas.error ?? materiais.error).message} aoTentar={() => { reservas.refetch(); materiais.refetch(); }} />
      : reservas.isLoading || materiais.isLoading ? <p role="status" className="text-sm text-texto-fraco">Carregando materiais…</p>
        : <>
          {(reservas.data?.temPendencia || !reservas.data?.controleMateriais) && <div className="mb-3 flex flex-wrap items-center gap-2 rounded-md border border-amber-200 bg-amber-50 p-3 text-sm text-amber-900"><AlertTriangle className="h-4 w-4 shrink-0" /><p className="flex-1">{!reservas.data?.controleMateriais ? "Pedido legado: o avanço de status continua manual, sem baixa de materiais. Aplique a ficha para ativar o controle." : "Há pendências de materiais ou ficha técnica. A aprovação foi mantida; resolva as pendências antes de iniciar a produção."}</p>{podeAplicarFichaDoPedido && <Botao variante="secundaria" tamanho="sm" disabled={ocupado} carregando={aplicarFicha.isPending} onClick={() => { setErro(""); aplicarFicha.mutate(); }}>Carregar ficha técnica</Botao>}</div>}
          {reservas.data?.pendenciasFicha.map((p) => <p key={p.produtoId} className="mb-2 text-sm text-amber-800">{p.produtoNome}: {p.motivo}.</p>)}
          {erro && !editando && <p role="alert" className="mb-3 rounded-md bg-red-50 p-3 text-sm text-red-700">{erro}</p>}
          {editando ? <div className="space-y-3">
            {erro && <p role="alert" className="rounded-md bg-red-50 p-3 text-sm text-red-700">{erro}</p>}
            {linhas.map((linha, i) => <div key={i} className="grid grid-cols-[minmax(0,1fr)_130px_36px] items-end gap-2"><Campo rotulo={i === 0 ? "Matéria-prima" : undefined}><Selecao required disabled={ocupado} value={linha.materiaPrimaId} onChange={(e) => setLinhas(linhas.map((x, j) => j === i ? { ...x, materiaPrimaId: e.target.value } : x))}><option value="">Selecione</option>{ativos.map((m) => <option key={m.id} value={m.id}>{comReferencia(m.referencia, m.nome)} ({m.unidade})</option>)}</Selecao></Campo><Campo rotulo={i === 0 ? "Quantidade" : undefined}><Entrada required type="number" min="1" step="1" disabled={ocupado} value={linha.quantidade} onChange={(e) => setLinhas(linhas.map((x, j) => j === i ? { ...x, quantidade: Number(e.target.value) } : x))} /></Campo><Botao variante="fantasma" tamanho="sm" aria-label="Remover material" disabled={ocupado} onClick={() => setLinhas(linhas.filter((_, j) => j !== i))} icone={<Trash2 className="h-4 w-4" />} /></div>)}
            <div className="flex flex-wrap justify-between gap-2"><Botao variante="secundaria" tamanho="sm" icone={<Plus className="h-3.5 w-3.5" />} onClick={() => setLinhas([...linhas, { materiaPrimaId: "", quantidade: 1 }])}>Adicionar material</Botao><div className="flex gap-2"><Botao variante="secundaria" tamanho="sm" onClick={() => setEditando(false)}>Cancelar</Botao><Botao tamanho="sm" carregando={salvar.isPending} icone={<Check className="h-3.5 w-3.5" />} onClick={() => { if (linhas.every((x) => x.materiaPrimaId && x.quantidade > 0) && new Set(linhas.map((x) => x.materiaPrimaId)).size === linhas.length) salvar.mutate(); else setErro("Escolha materiais sem repetir e informe quantidades maiores que zero."); }}>Salvar consumo</Botao></div></div>
          </div> : registros.length === 0 ? <p className="text-sm text-texto-fraco">Nenhum consumo registrado.</p> : <div className="space-y-2">
            <div className="grid grid-cols-[minmax(0,1fr)_5.5rem_6.5rem] gap-2 border-b border-borda pb-1 text-[11px] font-medium uppercase tracking-wide text-texto-fraco">
              <span>Matéria-prima</span><span className="text-right">Quantidade</span><span className="text-right">Situação</span>
            </div>
            {registros.map((x) => <div key={x.id} className="grid grid-cols-[minmax(0,1fr)_5.5rem_6.5rem] items-center gap-2 border-b border-borda pb-2 text-sm last:border-0 last:pb-0">
              <span className="min-w-0 break-words font-medium">{x.materiaPrimaNome}</span>
              <span className="numero text-right text-texto-suave">{fmt(x.quantidade)} {x.unidade}{x.ativa && <span className="block text-xs">Res. {fmt(x.quantidadeReservada)} · Pend. {fmt(x.quantidadePendente)}</span>}</span>
              <span className={`justify-self-end rounded-full px-2 py-1 text-xs text-center ${x.consumida ? "bg-blue-50 text-blue-700" : x.ativa ? "bg-amber-50 text-amber-800" : "bg-slate-100 text-slate-600"}`}>{x.situacao === "Consumida" ? "Baixada" : x.ativa ? "Reservada" : "Liberada"}</span>
            </div>)}
          </div>}
          {editavel && !editando && registros.some((x) => x.ativa) && <p className="mt-3 text-xs text-texto-fraco">Ao iniciar a produção, as quantidades reservadas serão baixadas do estoque físico.</p>}
        </>}
  </Cartao>;
}
