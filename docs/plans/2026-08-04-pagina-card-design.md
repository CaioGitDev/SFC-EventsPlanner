# Design — Página própria para o fight card (fricção E1)

Data: 2026-08-04 · Estado: desenho aprovado pelo Caio em sessão · Âmbito: correção da
fricção E1 de `docs/plans/2026-07-21-friccoes-evento-piloto.md` — capacidade já prometida
(backoffice de eventos e fight card, `docs/01-ambito-fase1.md`), zero funcionalidades novas

## Problema

Na noite do evento o operador trabalha o fight card a partir de `Admin/Events/Edit/{id}`,
onde o card é a **última** secção — depois de Nome, Data, Descrição, Local, Cidade, 2 links,
Slug, Banner, Poster e Guardar. A 375×812 isso é rolar o formulário inteiro para chegar às
ações de um combate.

O agravante não estava registado no E1 original: **10 redirects de operações do card aterram
todos no topo do `Edit`**. São os 6 handlers do próprio card (`MoveUp`, `MoveDown`,
`RemoveFight`, `CancelFight`, `NoContestFight`, `ReinstateFight`) mais `Fights/Add`,
`Fights/Replace` e os dois de `Fights/Result`. Reordenar o card com os botões ↑/↓ é
intrinsecamente repetitivo (mover um combate 3 posições = 3 POSTs) e cada POST devolve o
operador ao cimo do formulário.

Diagnóstico: a página está ordenada ao contrário do uso. O formulário do evento é trabalho
de **preparação** (mexe-se uma vez, semanas antes); o fight card é trabalho de **noite de
evento**.

## Decisões desta sessão

| Decisão | Escolha |
|---|---|
| Estrutura | **Página própria** `Admin/Events/Card/{eventId}` — separa preparação (Edit) de operação (Card). Alternativas descartadas: reordenar secções na mesma página (mais barato, mas o formulário continua no caminho) e só acrescentar âncora `#fight-card` (não resolve a entrada pela lista) |
| Rota | `@page "{eventId:guid}"` em `Pages/Admin/Events/Card.cshtml` — espelha exatamente `WeighIns.cshtml`, mesma pasta e mesma forma de rota. Descartado `/Events/{id}/Card` por divergir do padrão existente |
| Navegação | Botão **«Card»** por linha na lista de eventos, ao lado de «Editar»/«Apagar» — 1 toque desde a lista na noite do evento |
| Ações de estado | Publicar/Despublicar/Concluir/Cancelar evento ficam **só no `Edit`**. O `Card` leva link «Editar evento» no topo, para o «Concluir» do fim da noite ser 1 toque |
| `WeighIns` volta a | **`Card`** (não `Edit`) — fecha o ciclo operacional pesagem ↔ card |
| `Create` redireciona para | **`Edit`** (inalterado) — evento novo começa pelos metadados, não pelo card vazio |
| Estado do card | A regra `cardLocked` (evento `Completed`/`Cancelled` não altera card) migra tal e qual para o `Card` |

## 1. Página nova — `Pages/Admin/Events/Card.cshtml(.cs)`

Cabeçalho no padrão da `WeighIns`: nome do evento, data, badge de estado, e link
«Editar evento». Ações de topo: «Pesagem» (quando há combates) e «Adicionar combate»
(quando `!cardLocked`).

Corpo: a tabela do fight card migrada de `Edit.cshtml:122-248` sem alterações de conteúdo
— mesmas colunas, mesmos badges (Título, Amador, Cancelado, No contest), mesmo
`ResultSummary()`, mesmas ações por linha (Resultado, No contest, Cancelar, Reativar,
↑/↓, Substituir, Remover) e as mesmas confirmações `onsubmit`.

`CardModel` recebe os 6 handlers migrados de `EditModel`, com as mensagens `TempData`
inalteradas, incluindo o caso `CardOperationResult.HasResult` do `RemoveFight`. Todos
devolvem `RedirectToPage(new { eventId })`.

## 2. O que fica no `Edit`

Formulário de metadados, upload de banner/poster e as 4 transições de estado. Perde a
secção do card e os 6 handlers; ganha um link «Fight card». O helper privado
`FightStatusActionAsync` migra para `CardModel` (é usado só pelos handlers de combate);
`TransitionAsync`, `ReloadAsync` e `PopulateFormFrom` ficam.

## 3. Religação dos redirects — o núcleo da correção

| Origem | Antes | Depois |
|---|---|---|
| 6 handlers do card | topo do `Edit` | `Card` |
| `Fights/Add.cshtml.cs:97` | topo do `Edit` | `Card` |
| `Fights/Replace.cshtml.cs:69` | topo do `Edit` | `Card` |
| `Fights/Result.cshtml.cs:89` e `:105` | topo do `Edit` | `Card` |
| `WeighIns.cshtml` «Voltar ao evento» | `Edit` | `Card` |
| `Create.cshtml.cs:74` | `Edit` | `Edit` (inalterado) |

Como o card passa a ser o topo da página, nenhum destes precisa de fragmento `#`.

## 4. Lista de eventos

`Index.cshtml` ganha `<a asp-page="Card" asp-route-eventId="@evt.Id">Card</a>` antes de
«Editar». São 3 botões por linha; a coluna já é `text-end text-nowrap` e a tabela já está
em `table-responsive`, por isso não há alteração de layout a fazer.

## 5. Testes (TDD primeiro)

Lacuna encontrada nesta sessão: **nenhum teste atual asserta destinos de redirect** (zero
ocorrências de `Location` em `tests/Sfc.Web.Tests/Pages/`). Como o E1 é precisamente sobre
onde o operador aterra, a correção não pode assentar em cobertura inexistente.

- **`CardPagesTests` (novo):** GET serve o card com os combates pela ordem correta; GET de
  evento inexistente → 404; os 6 handlers executam a ação e redirecionam para `Card`;
  `RemoveFight` de combate com resultado mantém o combate e devolve o erro pt-PT;
  `cardLocked` (evento concluído/cancelado) esconde «Adicionar combate» e as ações de
  alteração do card.
- **Assertions de `Location` (novo):** `Fights/Add`, `Fights/Replace` e os dois handlers de
  `Fights/Result` redirecionam para `/Admin/Events/Card/{eventId}`. É a rede de segurança
  que faltava e o que impede a regressão do E1.
- **`EventPagesTests`:** os testes que hoje esperam a secção do card na resposta do `Edit`
  passam a apontar ao `Card`; os de transições de estado ficam inalterados.
- Smoke manual a 375×812 no fim: lista → «Card» → registar resultado → confirmar que se
  regressa ao card sem rolar.

## Fora desta sessão

Não se toca em E2 (passo de confirmação do resultado), E3 (pesagem em lote) nem P2
(`Fights/Edit` para catchweight) — continuam à espera de decisão do Caio. Nenhuma alteração
de domínio, persistência, migrations ou API pública. Antes do PR: `guardiao-ambito`,
`revisor-dominio` e `/security-review`.
