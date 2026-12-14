# IA experimental — 1.6 e 1.7 (2026-12-14)

Base: ea4d9b40019ee1433b6b39d6dae01af6c0cccc31 (beta-comunidade). Branch de código, sem DLL nova compilada. Os ZIPs e a DLL antigos nesta branch não contêm as mudanças abaixo.

## Mudanças
- Ataques NPC contra assentamentos: estimativa de poder com os mesmos fatores do combate simulado (habilidades, armamento, armadura, tecnologia, muralhas e ajuda já presente). Cautela aumenta após perdas; temperamento ainda influencia. Não é previsão garantida de vitória nem substitui combate em mapa.
- Recrutamento conta adultos elegíveis, preserva mão de obra e aumenta reserva no inverno.
- Expedições de fundação preservam trabalhadores e comida no assentamento de origem; descontam tempo estimado de viagem da comida dos colonos.
- Necessidade alimentar da facção é ponderada pelo consumo real.
- Pesquisa perde prioridade proporcionalmente à escassez local. As políticas do jogador não mudam.

## Compilação
Instale SDK .NET 10 para 1.7 e use Harmony 3 da instalação 1.7; para 1.6 mantenha DLLs e Harmony correspondentes. O projeto usa net10.0 e UnityStubs/Waylith na 1.7, net48 e UnityEngine na 1.6. Script gera ZIP local novo sem copiar DLL antiga ou bibliotecas do jogo. About.xml público permanece 1.6; o ZIP local recebe indicação experimental para a versão escolhida.

Exemplo (PowerShell, ajuste caminhos):
```powershell
.\tools\build-ai-test.ps1 -Version 1.7 -RimWorldDir "C:\Games\RimWorld" -HarmonyDll "C:\Games\RimWorld\Mods\Harmony\1.7\Assemblies\0Harmony.dll"
```
Referências: https://rimworldwiki.com/wiki/Modding_Tutorials/RimWorld_1.7_Mod_Updates e https://github.com/pardeike/HarmonyRimWorld.

## Checklist (ainda não executado)
1. Compilar nas duas versões; verificar erros de API, startup, Harmony e aba Censo/Exército, mapa, texturas e botões.
2. Cópia de campanha 1.6: carregar no 1.7, avançar dia, salvar e recarregar. Começar mundo novo também.
3. Testar aldeia com poucos adultos e muitos dependentes; garantir que não envia colonos sacrificando reservas.
4. Testar facção tribal sem armamento contra capital equipada/fortificada e inverso; observar guerra quando há força suficiente.
5. Comparar facção com fome e capital abastecida: produção, pesquisa, muralhas. Verificar se crescimento não ficou travado.
6. Testar fundação em desertos e longas rotas; verificar comida na partida e chegada. Verificar cidades regionais.
7. Comparar 60 dias e um ano com mesma seed e configurações: população, mortos, fome, colapsos, guerras, assentamentos e pesquisa. Ativar CSV. Usar cópia do save.
8. Executar self-tests existentes e rever expectativas que dependiam de expedições antigas. O runner selftest.ps1 atual é específico da 1.6.
9. Testar raids do storyteller e guerra contra jogador separadamente: lógica de alvo por poder vale para NPC contra assentamento, não prevê combate da colônia do jogador.
10. Se houver regressão, enviar Player.log e CSV e manter beta-comunidade intacta.

Limites: rota estimada, não simulação exata de abastecimento; sem garantia de vitória ou ausência de fome. A política não altera formato do save. Parâmetros iniciais de equilíbrio, não valores definitivos.
