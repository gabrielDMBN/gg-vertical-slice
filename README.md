# Guava Town

Neste recorte jogável de um faroeste, você é um caçador de recompensas contratado para recuperar a cidade de Guava Town. Depois do tutorial, você pode explorar a cidade e participar de **nove missões**, três de cada modalidade.

| Item | Minigame | Objetivo |
| --- | --- | --- |
| Laço Mustang | Captura | Acertar o cavalo marcado em verde enquanto ele corre. |
| Revólver Bullseye | Tiro em primeira pessoa | Acertar os bandidos sem atingir os reféns. |
| Coldre Billy the Kid | Duelo | Desviar na direção indicada pelas setas até o adversário ficar sem munição. Depois, esperar o sinal de saque e atirar. |

## Como abrir o projeto

1. Instale a **Unity 6000.3.12f1** pelo Unity Hub.
2. Em **Projects → Add**, selecione a pasta do repositório que contém `Assets`, `Packages` e `ProjectSettings`.
3. Abra o projeto e aguarde a Unity instalar os pacotes e importar os arquivos.
4. Abra a cena [Menu.unity](Assets/_Game/Scenes/Main/Menu.unity) e pressione **Play** para começar pelo menu principal.

## Controles

Os botões do controle aparecem na ordem Xbox / PlayStation.

| Ação | Teclado e mouse | Controle |
| --- | --- | --- |
| Andar | WASD ou setas | Analógico esquerdo |
| Interagir ou pular a fala atual | E | Y / Triângulo |
| Mirar no laço ou no tiro | Mover o mouse | Analógico direito |
| Preparar e lançar o laço | Segurar o botão direito e soltar | Segurar RT / R2 e soltar |
| Aproximar a mira no tiro | Segurar o botão direito | Segurar LT / L2 |
| Atirar em primeira pessoa ou no duelo | Botão esquerdo | RT / R2 |
| Desviar no duelo | W, A, S ou D | Direcional digital |
| Reiniciar o minigame | R | X / Quadrado |
| Pausar | Esc | Menu / Options |

Durante uma conversa, cada toque no botão de interação pula apenas a fala atual, mesmo enquanto o texto ainda está aparecendo. Isso também vale para os diálogos ativos do tutorial, em que você pode continuar se movimentando enquanto lê.

No minigame do laço, segurar o botão antes de soltar aumenta a precisão. No duelo, use **WASD** mesmo se estiver usando as setas para andar pela cidade.

## Como o código está organizado

Os scripts principais ficam em [Assets/_Game/Script](Assets/_Game/Script). Separei as regras do jogo da apresentação para poder ajustar animações, efeitos e interface sem precisar mexer nas regras de cada missão.

### Movimentação e interação

O `PlayerMovement` lê os comandos pelo Input System da Unity e usa a câmera como referência. Assim, ao apertar W, o personagem anda para a frente em relação ao que o jogador vê na tela. O script controla a aceleração, a desaceleração e a gravidade. O `CharacterController` da Unity aplica o movimento e lida com as colisões.

O `PlayerSpriteAnimation` acompanha a direção e a velocidade do personagem para escolher o sprite e ajustar o ritmo da animação. Essa divisão permite, por exemplo, trocar a animação de caminhada sem alterar a velocidade do personagem no cenário.

Quando o jogador se aproxima de um personagem ou de uma missão, o `PlayerInteraction` guarda essa opção e escolhe a mais próxima ao receber o comando de interação. Nas conversas, o `DialogueManager` controla a sequência das falas e o `DialogueView` exibe o texto aos poucos.

### Tutorial e trocas de cena

O `TutorialSequence` guia o jogador pelas conversas, pela apresentação dos itens e pelos primeiros desafios. Ele consulta o `WorldFlow` para saber em que etapa o jogador está e qual missão pode iniciar.

O guia do tutorial usa a malha de navegação da Unity (NavMesh) para encontrar caminhos entre os pontos de encontro. Quando o jogador recebe um item, o `ItemInspection` exibe o modelo 3D girando no painel. Para isso, uma câmera separada renderiza o item sobre um fundo transparente.

Ao entrar em uma missão na cidade, três passos ligam a exploração ao minigame.

1. O `WorldFlow` guarda a cena de origem e identifica a entrada usada pelo jogador.
2. O `SceneTransition` cobre a tela com o efeito de poeira, carrega a próxima cena em segundo plano e revela o cenário. Durante a troca, ele bloqueia novos pedidos de carregamento.
3. Ao sair do minigame, o `WorldFlow` usa os dados de origem para posicionar o personagem perto da entrada da missão. Se o jogador optar por tentar de novo, o jogo recarrega a cena do desafio.

### Missões e minigames

Cada missão tem um arquivo `Mission` com nome, descrição, dificuldade e cena de destino. Esses dados ficam em um `ScriptableObject`, um arquivo que posso editar pelo Inspector da Unity sem alterar o código.

Cada modalidade tem um script que coordena a partida. O `LassoMissionManager` avalia as capturas, o `FPSMissionSpawner` controla o aparecimento dos alvos e o `DuelMinigameManager` alterna entre os desvios e o momento do saque.

O laço é um exemplo dessa divisão. Quando o arremesso termina, `LassoController` avisa quais cavalos foram atingidos pelo evento `ThrowResolved`. O `LassoMissionManager` recebe esse aviso e avalia a jogada. Já o `LassoVisual` cuida de desenhar a corda.

Durante a partida, o `PointsPopup` mostra a pontuação perto do local da jogada. No laço, por exemplo, o jogador vê quantos pontos ganhou ao capturar um cavalo ou perdeu ao errar o arremesso.

### Progresso, recordes e configurações

O jogo salva os dados localmente com o `PlayerPrefs` da Unity. Cada sistema cuida de uma parte.

- **Progresso.** O `WorldFlow` salva a etapa do tutorial e, depois de concluí-lo, a entrada da última missão iniciada na cidade. Ao continuar o jogo, ele lê esses dados e leva o jogador de volta ao tutorial ou à cidade. Se o jogo for fechado durante um minigame, a rodada em andamento se perde.
- **Recordes.** O minigame só envia a pontuação para `Mission.RecordScore` em caso de vitória. Cada missão guarda a melhor pontuação entre as tentativas vitoriosas. Depois da primeira vitória, a entrada da missão ganha um contorno verde e o painel exibe um carimbo de conclusão.
- **Preferências.** O `GameMenuSettings` guarda os volumes de música e efeitos e as sensibilidades do mouse e do controle. Essas opções são mantidas quando o jogador apaga o progresso e os recordes.

### Música e efeitos sonoros

O `GameMusic` recebe um aviso sempre que uma cena termina de carregar e escolhe a música do menu, da exploração ou de cada minigame. Como o tutorial e a cidade compartilham a mesma faixa, a música continua de onde estava durante essa troca.

Para tocar um efeito, os outros scripts pedem o som pelo nome ao `GameSfx`. Ele consulta o `GameSfxCatalog` para encontrar o áudio e o volume configurado. Assim, posso trocar o som de um passo ou de um clique em um só lugar. O sistema também separa os sons da interface, da partida e do ambiente.

## Decisões e diferenciais

**Personagens em oito direções.** Eu queria aproveitar modelos e animações 3D com a aparência de sprites 2D. Tirar uma captura de tela de cada quadro de cada animação, em oito direções, levaria muito tempo. Por isso, criei o [SpriteBaker](Assets/SpriteBaker/README.md), uma ferramenta que automatiza as capturas e gera as folhas de sprites dentro da Unity. Ela fica em **Tools → Sprite Baker**.

**Uso de IA.** Usei IA como apoio em algumas partes do código do jogo, no desenvolvimento do SpriteBaker e na formatação deste README. Sempre revisei o código gerado antes de incorporá-lo ao projeto.

**Controles e recordes.** Os indicadores de interação acompanham a troca entre teclado e controle. Também é possível ajustar a sensibilidade do mouse e do controle separadamente e tentar superar o próprio recorde em cada missão.

**Progressão simplificada.** A ideia original era liberar os itens aos poucos. Como não havia tempo para implementar toda essa progressão, optei por apresentar os três itens principais no tutorial e deixar as missões disponíveis pela cidade.

## O que eu faria com mais tempo

Em um jogo completo, eu criaria um inventário em que cada novo item desbloquearia outros minigames pela cidade. Assim, o jogador teria motivos para voltar a lugares que já visitou.

Depois que o jogador concluísse todos os minigames, eu encerraria essa parte do jogo com uma **batalha contra um chefe**. O confronto reuniria a captura com o laço, a mira em primeira pessoa e os desvios e o saque do duelo.

Também substituiria a fonte do jogo por uma que tivesse suporte a todos os caracteres especiais utilizados nos textos em português. Atualmente, quando um caractere não está disponível na fonte principal, o TextMesh Pro utiliza uma fonte alternativa (fallback), o que pode gerar inconsistências visuais entre as letras de uma mesma palavra. Com essa mudança, seria possível manter a identidade visual dos textos em todo o jogo.

## Tempo de teste

Testei cada seção assim que terminei de implementá-la e fui ajustando a jogabilidade até ficar agradável. Além desses testes ao longo do desenvolvimento, dediquei **aproximadamente um dia** a testar o jogo completo.

## Créditos e licenças

Criei a maior parte dos elementos da interface (UI), incluindo os indicadores exibidos durante as partidas (HUD), usando Figma, Canva e Paint.NET. Para editar os sons do jogo, usei o Audacity.

### Animações, áudio, modelos e fontes

| Recurso | Origem e licença |
| --- | --- |
| Animações | [Mixamo, da Adobe](https://helpx.adobe.com/creative-cloud/faq/mixamo-faq.html). Animações gratuitas para uso em jogos, sem cobrança de royalties. |
| Efeitos sonoros | Todos os áudios que baixei do [Pixabay](https://pixabay.com/service/license-summary/) e do YouTube para o jogo foram disponibilizados para uso comercial gratuito, sem cobrança de royalties, conforme as condições de cada licença. |
| Modelo do laço | Grab3D, [CC0 1.0](Assets/_Game/Mesh/Lasso/LICENSE.txt). |
| Botas | [Stylized Asset License](Assets/Stylized%20Boots/Stylized%20Asset%20License.pdf). Permite o uso no jogo e proíbe a redistribuição dos arquivos do modelo. |
| Fontes | [Bevan](Assets/_Game/Font/Bevan/OFL.txt), de The Bevan Project Authors, e [Bree Serif](Assets/_Game/Font/Bree_Serif/OFL.txt), da TypeTogether. Ambas sob a SIL Open Font License 1.1. |

### Pacotes da Unity Asset Store

As páginas dos pacotes abaixo indicam a [licença padrão da Unity Asset Store](https://unity.com/legal/as-terms). A lista inclui os recursos importados no projeto, inclusive ferramentas de edição.

| Categoria | Pacote e autoria |
| --- | --- |
| Cenários | [POLYGON Western Frontier](https://assetstore.unity.com/packages/3d/environments/historic/polygon-western-frontier-pack-art-by-synty-130564), da Synty Studios · [Wild West Low Poly Pack](https://assetstore.unity.com/packages/3d/props/wild-west-low-poly-pack-385474), da Aletheia · [Low Poly Wild West Environment & Props](https://assetstore.unity.com/packages/3d/environments/historic/low-poly-wild-west-environment-props-96506), da RORU Game Studio |
| Personagens e cavalos | [Low Poly Cowboy](https://assetstore.unity.com/packages/3d/characters/humanoids/humans/low-poly-cowboy-49698), da MalberS Animations · [Low Poly Western Starter Pack](https://assetstore.unity.com/packages/3d/characters/low-poly-western-starter-pack-383104), de tt-3D · [Stylized Low Poly Animated Horse Pack](https://assetstore.unity.com/packages/3d/characters/animals/mammals/stylized-low-poly-animated-horse-pack-137631), da Imitation Studios |
| Objeto | [Revolver Gun (Low Poly)](https://assetstore.unity.com/packages/3d/props/guns/revolver-gun-low-poly-221659), de eretichable |
| Música | [Outlaw Loops – Modern Western Music](https://assetstore.unity.com/packages/audio/music/outlaw-loops-modern-western-music-309577), de Josh Lim |
| Efeitos | [Procedural fire](https://assetstore.unity.com/packages/vfx/particles/fire-explosions/procedural-fire-141496), da Hovl Studio · [Free Stylized Smoke Effects Pack](https://assetstore.unity.com/packages/vfx/particles/fire-explosions/free-stylized-smoke-effects-pack-226406), da Maiami Studio |
| Shaders e contornos | [Gritline Toon Shader](https://assetstore.unity.com/packages/vfx/shaders/toon-shader-urp-318895), de Warpdev · [Quick Outline](https://assetstore.unity.com/packages/tools/particles-effects/quick-outline-115488), de Chris Nolet · [Advanced Outline Shader](https://assetstore.unity.com/packages/vfx/shaders/advanced-outline-shader-384346), de IT'S KIRU |
| Ferramentas | [Fracture Tool Free](https://assetstore.unity.com/packages/tools/physics/fracture-tool-free-410372), da Naxo Studios. Inclui EzySlice, de David Arayan, sob [licença MIT](Assets/FractureTool/ExternalLibraries/EzySlice/LICENSE). |

### Pacotes do Unity Package Manager

O [manifesto](Packages/manifest.json) registra os pacotes instalados diretamente. As versões das dependências estão no [arquivo de versões](Packages/packages-lock.json). As licenças abaixo constam nos arquivos `LICENSE.md` dos pacotes.

| Licença | Pacotes |
| --- | --- |
| Unity Companion License | Universal RP 17.3.0, Shader Graph 17.3.0, Unity Toon Shader 0.16.1-preview, Cinemachine 3.1.8, Input System 1.19.0, AI Navigation 2.0.11, Unity UI 2.0.0, Timeline 1.8.11 e Test Framework 1.6.0 |
| Unity Package Distribution License | 2D Sprite 1.0.0, Unity Version Control 2.11.4, Multiplayer Center 1.0.1 e Visual Scripting 1.9.11 |
| MIT | Integrações com JetBrains Rider 3.0.39 e Visual Studio 2.0.26 |

O modelo de exemplo SD Unity-Chan, da Unity Technologies Japan, acompanha o Unity Toon Shader e tem [licença própria](Assets/Samples/Unity%20Toon%20Shader/0.16.1-preview/URP/UnityChan/UnityChanLicense.txt).
