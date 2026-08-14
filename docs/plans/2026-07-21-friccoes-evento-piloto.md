# Lista de fricções — evento piloto

Estado: **preliminar.** Contém a passagem estrutural (medida pelo Claude no backoffice a
375×812) e as pendências herdadas confirmadas contra o código. **Falta a passagem humana**
do Caio — cronometragem real dos 12 combates e os três desvios (falha de peso, substituição,
resultado corrigido) — que vai acrescentar linhas a esta tabela.

**Regra de corte:** é *correção* se `docs/01-ambito-fase1.md` já promete a capacidade e ela
está lenta, confusa ou partida. É *funcionalidade nova* se for preciso **editar** esse
documento para a justificar — e aí vai para `docs/ideias-parqueadas.md`, não se implementa
nesta fase.

O `guardiao-ambito` valida a classificação **quando a lista estiver completa** (depois do
ensaio do Caio). Não corre ainda sobre uma lista parcial, porque os três desvios são
precisamente onde podem nascer tentações de funcionalidade nova.

## Passagem estrutural (medida)

Medido contra um evento publicado no backoffice, viewport de telemóvel (375×812), com os
tempos de resposta lidos dos logs do servidor.

| # | Fricção | Onde dói | Evidência | Custo | Classificação |
|---|---|---|---|---|---|
| E1 | ✅ **CORRIGIDO.** Fight card no fundo do formulário de edição do evento: para chegar às ações de um combate abria-se «Editar» e percorria-se o formulário todo antes de ver o card. Ao investigar, o problema era maior do que aqui registado — **10 operações do card redirecionavam para o topo do formulário**, incluindo os botões ↑/↓ de reordenação (mover um combate 3 posições = 3 regressos ao topo). **Correção:** o card passou para página própria `Admin/Events/Card/{eventId}`, com botão «Fight card» na lista de eventos (1 toque), todas as operações a redirecionar para lá e os links de «Cancelar»/«Voltar» dos formulários de combate igualmente religados. O `Edit` ficou só com metadados e transições de estado. | No telemóvel, entre combates, cada regresso ao evento aterrava no topo do formulário. Repetia-se 12+ vezes numa noite. | `Pages/Admin/Events/Edit.cshtml` — o card era a última secção; medido a 375×812. | Médio (rolagem repetida, sem cliques extra) | **Correção concluída.** Design e plano em `docs/plans/2026-08-04-pagina-card-{design,plan}.md`. Coberto por `CardPagesTests` (9 testes, os 6 handlers) + assertions de `Location` em `FightPagesTests`/`ResultPagesTests` — cobertura de destino de redirect que **não existia** no repo. |
| E2 | **Registo de resultado tem passo de confirmação.** Preencher → «Rever resultado» → página de revisão → «Confirmar». | Um page load e um toque extra por combate. Em 12 combates, 12 recargas extra em rede fraca. **Mas é uma salvaguarda deliberada** contra registar o vencedor errado à pressa. | Fluxo `Result.cshtml` com handlers `?handler=Review` e `?handler=Confirm` (confirmado na rede). | Baixo, mas multiplicado por 12 | A decidir com o Caio: manter (segurança) vs. gravação direta com desfazer |
| E3 | **Pesagem grava um atleta de cada vez, com page load por atleta.** A grelha tem um mini-formulário «Gravar» por canto; não há gravação em lote. | 12 combates = 24 atletas = 24 submissões de página inteira, cada uma uma espera em rede fraca de pavilhão. | `WeighIns.cshtml` — um `<form>` por atleta, POST completo (sem AJAX). | Médio (24 recargas) | A decidir com o Caio: aceitável para Fase 1 vs. gravação em lote (roça funcionalidade nova) |
| E4 | Tempo de resposta do servidor **não é fricção.** | — | POSTs de resultado e queries de card: operações de BD entre 2 e 48ms nos logs. | Nenhum | Sem ação |
| E5 | **A tabela da lista de eventos não cabe no telemóvel — pré-existente, descoberto ao verificar o E1.** A 375×812 a tabela mede 499px; a coluna de ações fica parcialmente fora do ecrã e é preciso arrastar a tabela na horizontal para lá chegar (a página não rola, o `table-responsive` rola por dentro). **Não é regressão do E1:** medido com o botão «Fight card» removido, a tabela continua a 499px e o «Editar» já estava em `left:382`, fora do ecrã. O botão «Fight card» ficou em `left:298` — mais alcançável do que o «Editar» alguma vez foi. | Custa um arrasto horizontal antes do "1 toque" prometido, na noite do evento. | Medido por JS a 375×812 em `Admin/Events`: `tableWidth:499`, `viewport:375`. | Baixo (o card também se alcança pelo «Editar», e o E1 tirou o `Edit` do caminho crítico) | **Correção, fora do âmbito do E1** (seria redesenhar a lista para telemóvel — esconder colunas ou passar a cartões). A decidir com o Caio. |

## Pendências herdadas (confirmadas contra o código)

| # | Fricção | Evidência | Classificação |
|---|---|---|---|
| P1 | ✅ **CORRIGIDO.** RGPD: pesagem pública expunha nome + peso corporal de atleta sem consentimento. A linha usava `card.Name` (único campo que sobrevivia à redação) + `OfficialWeightKg`; com menores sem consentimento no dataset, publicaria nome + peso corporal de menor. **Fix:** `GetEventWeighInsAsync` agora omite por completo a linha de pesagem de qualquer atleta sem `PublicProfileConsent` (redigir só o nome deixaria o peso passar). Coberto por `WeighIns_OmitAthleteWithoutConsent`. | `PublicContentService.cs` `GetEventWeighInsAsync` | **Correção — bloqueador resolvido** (ADR-004). |
| P2 | **Sem `Fights/Edit` para renegociar peso combinado.** Após falha de peso, o card só permite cancelar ou apagar-e-recriar o combate; não há edição para acordar um catchweight. | `Pages/Admin/Events/Fights/` tem `Add`, `Replace`, `Result` — não `Edit`. | A decidir: o âmbito prevê cancelar (`01-ambito-fase1.md:14`), mas a realidade do domínio renegoceia. Pode ser funcionalidade nova. |
| P3 | **Bandeiras vs `Nationality` texto livre.** O portal promete bandeiras mas `Nationality` é texto livre; `flags.ts` cobre ~30 países e degrada em silêncio. | `portal/lib/flags.ts` | Correção menor (qualidade de dados), ou nada. |
| P4 | Eventos cancelados continuam públicos se alguma vez publicados. | design de eventos | A decidir com o ensaio. |
| P5 | A linha de pesagem pública (`PublicWeighInRow`) não indica o estado do combate. | `PublicApi.cs:56` | A decidir com o ensaio. |
| P6 | `ReinstateFight` mantido sem estar literal no prompt 03. | `EventService.cs:414` | A decidir com o ensaio. |

## Achado de dados (do review da Task 6)

| # | Item | Estado |
|---|---|---|
| D1 | **Superfights cross-disciplina uniformes:** todos os 20 combates do dataset têm exatamente um canto cuja disciplina pessoal difere da disciplina do combate. Parece deliberado mas 20/20 é suspeito. | **Confirmar com o Caio** se é intencional. Não é mislead perigoso — o portal mostra a disciplina do combate. |

## Achados dos gates de âmbito/domínio (pré-PR)

| # | Item | Estado |
|---|---|---|
| G1 | **Importador reindexa a ordem dos combates em silêncio.** `SeedImporter.AddFightsAsync` ordena por `order` do CSV mas `Event.AddFight` reatribui a posição sequencialmente (`_fights.Count + 1`); um buraco ou duplicado na coluna `order` do Excel real seria reindexado 1..N sem erro, ao contrário de outros problemas de linha que são reportados. Invisível no dataset atual (ordens contíguas). | Limitação conhecida do importador — validar contiguidade por evento quando o Excel real chegar. Correção. |
| G2 | Revisor-dominio assinalou `fights.csv:4` (Carla vs Sofia) como amador em combate pro — **falso positivo** por desalinhamento de colunas (`is_amateur=1`, o `0` é o `is_title_fight`). Verificado programaticamente: os 20 combates são coerentes. | Sem ação. |
| G3 | Dataset não tem nenhum atleta sem clube, embora `ClubId` seja opcional e "free agents" sejam reais. | Melhoria de cobertura do mock, não bloqueia. |

Vereditos dos gates: **guardiao-ambito APROVADO** (nada fora de âmbito); **revisor-dominio** confirmou o motor de agregação de records correto e o RGPD (P1) como bloqueador real e bem caracterizado.

## A preencher no ensaio do Caio

- **Cronometragem real** por combate (meta < 30s) — o número humano, não a medição estrutural.
- **Desvio 1 — falha de peso:** dar peso oficial acima do limite e tentar resolver com peso
  combinado. Esperado: bater na ausência de `Fights/Edit` (P2).
- **Desvio 2 — substituição de última hora:** trocar um atleta num combate já com pesagem
  gravada; confirmar o que acontece à pesagem do substituído.
- **Desvio 3 — resultado errado:** gravar um vencedor errado, confirmar o record no perfil,
  corrigir, confirmar que o record reverteu.
- **RGPD ao vivo (P1):** publicar o evento com pesagens aprovadas e ler
  `/events/<slug>/results` no portal, procurando os menores sem consentimento.
- **Lighthouse** mobile em `/`, `/events/<slug>`, `/fighters/<slug>`, `/events/<slug>/results`.
