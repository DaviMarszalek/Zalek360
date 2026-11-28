import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import { AlertasDoPedido, alertasExibidos } from "./AlertasPedido";
import type { AlertasPedido } from "@/types/api";

const semAlertas: AlertasPedido = { semFichaTecnica: false, faltaMaterial: false, materiaisEmFalta: [], prazoVencido: false };

afterEach(cleanup);

describe("alertasExibidos", () => {
  it("não exibe nada sem alertas ou sem dados", () => {
    expect(alertasExibidos(semAlertas)).toEqual([]);
    expect(alertasExibidos(undefined)).toEqual([]);
  });

  it("mantém a ordem fixa e leva os materiais só para a falta de material", () => {
    const lista = alertasExibidos({ semFichaTecnica: true, faltaMaterial: true, materiaisEmFalta: ["Tecido (faltam 3 un)"], prazoVencido: true });
    expect(lista.map((a) => a.rotulo)).toEqual(["Sem ficha técnica", "Falta material", "Prazo vencido"]);
    expect(lista.map((a) => a.detalhes)).toEqual([[], ["Tecido (faltam 3 un)"], []]);
  });
});

describe("AlertasDoPedido", () => {
  it("não renderiza a lista quando o pedido não tem pendência", () => {
    const { container } = render(<AlertasDoPedido alertas={semAlertas} />);
    expect(container.innerHTML).toBe("");
  });

  it("descreve os materiais em falta numa dica acessível por teclado, que fecha com Esc", async () => {
    const aoClicarLinha = vi.fn();
    render(<div onClick={aoClicarLinha}><AlertasDoPedido alertas={{ ...semAlertas, faltaMaterial: true, prazoVencido: true, materiaisEmFalta: ["Linha (faltam 1.200 un)", "Tecido (falta 1 un)"] }} /></div>);
    expect(screen.getByRole("list", { name: "Pendências do pedido" })).toBeTruthy();
    expect(screen.getByText("Prazo vencido")).toBeTruthy();
    expect(screen.queryByText("Sem ficha técnica")).toBeNull();

    const dica = screen.getByRole("tooltip", { hidden: true });
    expect(dica.hidden).toBe(true);
    await userEvent.tab();
    const gatilho = document.activeElement as HTMLElement;
    expect(gatilho.textContent).toContain("Falta material");
    expect(gatilho.getAttribute("aria-describedby")).toBe(dica.id);
    expect(dica.hidden).toBe(false);
    expect(dica.textContent).toContain("Linha (faltam 1.200 un)");
    expect(dica.textContent).toContain("Tecido (falta 1 un)");

    fireEvent.keyDown(gatilho, { key: "Escape" });
    expect(dica.hidden).toBe(true);

    fireEvent.click(gatilho);
    expect(aoClicarLinha).not.toHaveBeenCalled();
  });
});
