"use client";

import * as React from "react";
import { cn } from "@/lib/utils";

/**
 * Dica (tooltip) acessível: o gatilho recebe foco pelo teclado, aponta para o conteúdo com `aria-describedby`,
 * abre ao passar o mouse ou focar e fecha com Esc, ao sair ou ao rolar a página.
 * O balão usa posição fixa para não ser cortado por tabelas com rolagem ou células com `overflow-hidden`.
 */
export function Dica({ conteudo, children, className }: { conteudo: React.ReactNode; children: React.ReactNode; className?: string }) {
  const id = React.useId();
  const gatilho = React.useRef<HTMLSpanElement>(null);
  const [posicao, setPosicao] = React.useState<{ top: number; left: number } | null>(null);

  const mostrar = React.useCallback(() => {
    const r = gatilho.current?.getBoundingClientRect();
    if (!r) return;
    const largura = Math.min(288, window.innerWidth - 16);
    setPosicao({ top: r.bottom + 6, left: Math.max(8, Math.min(r.left, window.innerWidth - largura - 8)) });
  }, []);
  const esconder = React.useCallback(() => setPosicao(null), []);

  React.useEffect(() => {
    if (!posicao) return;
    window.addEventListener("scroll", esconder, true);
    window.addEventListener("resize", esconder);
    return () => { window.removeEventListener("scroll", esconder, true); window.removeEventListener("resize", esconder); };
  }, [posicao, esconder]);

  return (
    <span ref={gatilho} tabIndex={0} aria-describedby={id}
      onMouseEnter={mostrar} onMouseLeave={esconder} onFocus={mostrar} onBlur={esconder}
      onClick={(evento) => evento.stopPropagation()}
      onKeyDown={(evento) => { if (evento.key === "Escape" && posicao) { evento.stopPropagation(); esconder(); } }}
      className={cn("inline-flex cursor-help rounded focus:outline-none focus-visible:ring-2 focus-visible:ring-primaria/40", className)}>
      {children}
      <span id={id} role="tooltip" hidden={!posicao} style={posicao ? { position: "fixed", top: posicao.top, left: posicao.left } : undefined}
        className="z-50 w-max max-w-72 whitespace-normal rounded-md bg-slate-900 px-2.5 py-1.5 text-left text-xs font-normal leading-relaxed text-white shadow-lg">
        {conteudo}
      </span>
    </span>
  );
}
