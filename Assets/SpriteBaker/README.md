# Sprite Baker para Unity 6

O Sprite Baker renderiza uma hierarquia 3D para PNGs RGBA em uma RenderTexture, na resolução escolhida. A janela fica em **Tools > Sprite Baker**. O projeto usa Unity **6000.3.12f1**, URP **17.3.0** e o pacote integrado **2D Sprite** (`com.unity.2d.sprite`), usado para recortar as células e manter seus IDs em reexportações. Para usar a ferramenta em outro projeto Unity 6 URP, copie `Assets/SpriteBaker` e instale o mesmo pacote pelo Package Manager.

## Primeira captura

1. Abra a cena de preparação em `Assets/_Game/Scenes/ToolSpriteBaking/SpriteBaking.unity` ou a cena do jogo. Selecione um modelo importado, um prefab ou um objeto da cena. **Seleção** preenche o campo com o objeto selecionado no Unity.
2. Deixe **Raiz da animação** vazia para localizar o primeiro Animator ou componente Animation. Em hierarquias com vários Animators, arraste o GameObject do componente que deve receber o clip. Para clips que animam apenas transforms ou outras propriedades, use a raiz em relação à qual os bindings foram criados.
3. Adicione os clips ou use **Clips do modelo** para listar os clips do Animator Controller, do componente Animation e do asset importado. Para um objeto estático, marque **Pose estática**. Para capturar uma pose de um clip, selecione **Instant** e informe o instante em segundos.
4. Defina câmera, resolução, direções e pivô. Use **Renderizar** e os fundos quadriculado, claro e escuro para inspecionar a imagem. **Canal alpha** mostra a máscara. A cruz indica o pivô e a moldura delimita a imagem. A ferramenta avisa quando o alpha toca uma borda.
5. Use **Gerar animação / pose selecionada** para exportar o clip selecionado no preview em todas as direções configuradas, ou **Processar todos os clips**. A captura pode ser pausada ou cancelada na janela. A confirmação de substituição aparece antes de alterar arquivos existentes.

### Humanoid, Generic e estático

- Para um cowboy com Avatar Humanoid, selecione o prefab e adicione Idle, Walk e Run do projeto. O Animator da raiz precisa ter um Avatar Humanoid válido. Clipes Humanoid podem usar retargeting do Unity.
- Para um cavalo ou quadrúpede, selecione o modelo Generic, o Animator e clipes criados para a hierarquia correspondente. Experimente 512 × 256, ajuste a região para incluir cabeça, crina e cauda e escolha **Ground**, **Transform** ou **LocalPoint** para ancorar o sprite no solo. **Transform** é avaliado na pose inicial da sessão para fixar a âncora. **Ground** usa o ponto inferior no centro dos bounds iniciais. Os nomes e a quantidade de ossos são livres.
- Para veículos, objetos com vários materiais e props, a raiz pode conter vários MeshRenderers e SkinnedMeshRenderers. **Pose estática** captura a hierarquia atual sem Animator. Animadores e bindings Generic são validados quanto à raiz e aos caminhos de transforms e meshes.
- **Fixar transform da raiz** conserva posição, rotação e escala da raiz do modelo. Para Animators de cópias temporárias, também desativa a aplicação de Root Motion durante a avaliação. Se o root motion for aplicado a um filho ou transferido para Rigidbody ou outro sistema pelo código do jogo, prepare um clip in-place ou use uma cópia dedicada.

## Câmera, escala e direções

**Câmera de origem** herda as configurações do componente Camera e da configuração adicional URP, incluindo o renderer, a máscara, o pós-processamento e a stack. Selecione a câmera **Base**, com os overlays desejados habilitados. Com o campo vazio, a ferramenta cria uma câmera dedicada. Na cena atual, **Renderizar na câmera original** usa o próprio componente, incluindo scripts e callbacks associados. Desmarque para usar uma câmera dedicada com as configurações copiadas. Scripts da câmera original continuam na câmera original.

**Transform e projeção exatos** usa o transform e a projeção da câmera de origem como base. O alvo de saída sempre usa a dimensão configurada e um clear de cor sólida apropriado para alpha. No modo de câmera exata, a proporção óptica da origem é mantida, então configure a dimensão do PNG com a mesma proporção ou habilite uma proporção personalizada. Na câmera manual, a proporção padrão é largura ÷ altura. Na câmera dedicada, os overlays herdam as configurações copiadas de cada câmera.

Na câmera manual, **Frente**, **Costas**, **Lateral**, **3/4** e **Topo** preenchem os valores iniciais de pitch, yaw e roll. Use os campos numéricos para qualquer ângulo. **Offset do alvo**, **Offset da posição**, **Distância** e **Pan** ajustam o ponto de interesse e a composição. Arraste no preview para orbitar, use Alt + arrastar para roll, arraste com o botão do meio para pan e use a roda para zoom. O zoom manual pela roda passa para o enquadramento manual.

- **Ortográfica** usa Orthographic Size. A câmera mantém uma escala comum para todos os frames e direções. **Perspectiva** usa Field of View. Profundidade e rotação podem produzir variações naturais de escala aparente.
- **Enquadramento automático** percorre os instantes de todos os clips e direções selecionados antes de capturar, incluindo a geometria avaliada de SkinnedMeshRenderers. Ele fixa um enquadramento comum, com margem para acessórios e outline. Posicione a câmera manualmente para enquadrar só parte do personagem ou reproduzir um enquadramento exato. Efeitos de tela e partículas emitidas depois da pré-análise podem exigir margem adicional.
- Pivôs **Center**, **Ground**, **Transform** e **LocalPoint** projetam uma âncora fixa do mundo. **Normalized** define a posição diretamente no retângulo 2D, entre 0 e 1. A âncora mantém o mesmo pivô nas sequências da sessão. Use **Presets do projeto** para reutilizar resolução, enquadramento, escala, pivô, direções e configurações de exportação em outros modelos. Pivôs do tipo **Transform** são resolvidos pelo caminho dentro do modelo selecionado. Para repetir exatamente a escala entre seleções diferentes de clips, salve valores manuais, pois o ajuste automático usa os bounds do conjunto escolhido.
- Os presets de direção usam incrementos de 45°. O ângulo zero parte da vista ajustada na câmera. Em yaw zero, a câmera manual está do lado −Z. O eixo frontal selecionado compensa a orientação do asset a partir dessa referência. Use **Offset frontal** para corrigir a pose inicial ou ajustar a convenção do seu jogo.
- Em **Eight**, os arquivos usam os sufixos do `PlayerSpriteAnimation` na ordem `S`, `SL`, `L`, `NL`, `N`, `NR`, `R` e `SR`. Ajuste a câmera e o eixo frontal para que `S` mostre o modelo de frente.
- **One** aceita nome e ângulo livres. **Four** captura N, E, S e W. **Five** captura N, NE, E, SE e S. Para os lados espelhados, reutilize NE, E e SE com `SpriteRenderer.flipX` e verifique itens assimétricos ou pivôs fora do centro. **Eight** captura os oito ângulos. **Custom** aceita qualquer coleção de rótulos e ângulos.
- **Rotacionar modelo** mantém a câmera fixa e gira o modelo ao redor da âncora de enquadramento durante o render. **Orbitar câmera** mantém a orientação do modelo e move a câmera ao redor da âncora. As opções podem produzir iluminação diferente.

## Edit Mode e Play Mode

**Edit Mode** usa AnimationMode para avaliar poses em instantes definidos. A cena isolada fica em uma preview scene do editor. A opção de iluminação da cena leva as luzes ativas para a preparação isolada. Na cena atual, a ferramenta usa a iluminação, os volumes e o cenário disponíveis segundo o filtro de captura. Use Edit Mode para props, clips e efeitos que funcionam sem inicialização do jogo.

**Play Mode** pode iniciar do editor ou ser usado com o jogo já em execução. Para iniciar automaticamente, salve as cenas das referências selecionadas. A janela guarda a seleção na transição e retorna ao Edit Mode após uma sessão que ela iniciou. Se o jogo já estava rodando, selecione a instância real no Hierarchy, escolha **CurrentScene**, marque **Usar instância ativa** e selecione a câmera do jogo. Para uma cópia temporária em uma cena aditiva, use **Isolated**. A cópia usa meshes e materiais próprios vinculados aos renderers antes de Awake. Scripts da cena e efeitos dependentes de managers continuam a usar o contexto do jogo. Reserve uma camada para a captura e confira se os filtros de luz, renderer e overlays aceitam essa camada.

1. Em **Sampled**, o driver aplica a pose por Playables antes do Update dos scripts. Raízes sem Animator e clips Legacy podem ser amostrados em uma cópia. Para **GameTime**, o clip roda no relógio do jogo, usando Animator ou um componente Animation com o clip Legacy. Use enquadramento manual nesse modo. O driver captura no primeiro frame do jogo que alcança o instante pedido e sinaliza cadências que pulam um instante inteiro.
2. **Frames de warm-up** dá tempo para Awake, Start, Update, LateUpdate e para o histórico do renderer. O passo controlado, quando habilitado, altera temporariamente `Time.captureDeltaTime`. A pausa da captura deixa o jogo e os efeitos continuarem rodando. Física, partículas, histórico e scripts podem mudar nesse intervalo.
3. Depois dos LateUpdates usuais, a câmera Base recebe um `RenderPipeline.StandardRequest`. O URP renderiza a stack para a RenderTexture, executa as Renderer Features e resolve o pós-processamento. `ReadPixels` sincroniza a leitura antes de usar o frame. Preview e exportação passam pelo mesmo renderer. Os estados de câmera, camadas e visibilidade são restaurados após cada requisição. [Unity 6 RenderPipeline.SubmitRenderRequest](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Rendering.RenderPipeline.SubmitRenderRequest.html)
4. **Cancelar** descarta a exportação em preparação. Time.captureDeltaTime, a avaliação do clip, as poses sob controle da sessão e os alvos off-screen são restaurados ou liberados.

A opção **Isolar por camada** filtra a renderização e evita cenário e UI de outras camadas. A cena isolada em Play Mode e as cópias na cena atual também usam a camada de captura. Na câmera original, o culling dos overlays é intersectado com essa camada durante o render. **Capturar partículas** controla os ParticleSystemRenderers do modelo. **Modelo projeta sombras** controla o shadow casting dos seus renderers. Para sombra no sprite, a cena precisa de um receptor cujo shader escreva a cobertura desejada no alpha. Use a máscara da câmera para escolher o que entra na composição. A ferramenta não inclui gizmos nem usa a resolução ou os pixels da Game View.

## Transparência, outlines e pós-processamento

- Comece com **Native**. Para pós-processamento, habilite **Alpha Processing** no URP Asset ativo da captura. Os assets PC e Mobile deste projeto atualmente têm esse campo desativado. Para HDR em intermediários do URP, escolha um formato de cor que preserve alpha, como a configuração HDR de 64 bits, ou desative HDR na câmera de preparação se a aparência permitir. Confira o alpha no preview depois de qualquer mudança. [URP Asset e Alpha Processing](https://docs.unity3d.com/6000.0/Documentation/Manual/urp/universalrp-asset.html)
- O contorno precisa contribuir para a cobertura fora da silhueta. Para shader ou Renderer Feature com composição de transparência, confira as operações de blend e escrita do alpha na saída final. Para um fragmento de outline com cobertura `a`, use composição de cobertura source-over conforme o blend do shader. Em tela cheia, preserve o alpha anterior onde o efeito não desenha.
- Os shaders de preenchimento de QuickOutline e AdvancedOutline presentes neste projeto usam `ColorMask RGB`. Para esses shaders, use **TwoBackgrounds** quando o outline puder ser composto sobre preto e branco, ou use um shader compatível com escrita de alpha. A ferramenta detecta esses shaders conhecidos e indica a correção. Evite habilitar Native só porque o contorno aparece sobre o fundo escuro do preview.
- **TwoBackgrounds** faz dois renders da mesma pose sobre preto e branco e recupera cobertura e cores de primeiro plano no espaço de cor ativo. O procedimento conserva contornos pretos e pixels semitransparentes quando a composição admite recuperação. Para essa opção, evite TAA, bloom, tonemapping e efeitos que reagem à cor do fundo ou mudam entre os dois renders. A ferramenta rejeita discrepâncias de cor detectáveis ou um resultado sem pixels transparentes.
- Se um shader entrega RGB premultiplicado com alpha correto, **Converter alpha premultiplicado** converte para o PNG de alpha direto esperado pelo SpriteRenderer usual. Inspecione a imagem nos fundos claro e escuro. Aplique essa opção de acordo com o material de captura.

## Spritesheets e reprodução no jogo

Uma sequência de 12 frames de 256 × 256, com quatro colunas e padding zero, sai em 1024 × 768. As células começam no canto superior esquerdo e seguem por linhas. O padding é transparente. Ao atingir o limite escolhido, o limite da GPU ou o orçamento de memória por página, a sequência é dividida em páginas numeradas. A numeração dos sprites continua através das páginas.

```text
Assets/Sprites/Cowboy/Idle/Idle_N.png
Assets/Sprites/Cowboy/Idle/Idle_NE.png
Assets/Sprites/Cowboy/Idle/Idle_N.anim
Assets/Sprites/Cowboy/Idle/Frames/Idle_N/Idle_N_0000.png
```

O importador configura PPU, filtro, compressão, alpha de entrada, pivô e células de tamanho uniforme. Para reproduzir, crie um GameObject com SpriteRenderer e Animator no mesmo objeto, crie um Animator Controller e arraste os `.anim` gerados para ele como estados. Para animar direções, selecione o estado da direção no código ou com parâmetros do Animator. A ferramenta gera os clips 2D. O Controller e as transições do jogo são configurados no projeto.

A amostragem por FPS usa passos de `1/FPS` a partir do instante inicial. Com quantidade de frames, os instantes ficam equidistantes. Loops omitem o endpoint. Clips sem loop podem incluir o último frame, inclusive quando o intervalo final é parcial. O clip 2D usa o tempo relativo de cada amostra e a duração do recorte. Pose estática e instante único duram um frame no FPS escolhido.

Quando o último sprite amostrado fica no endpoint ou sobra um intervalo parcial, o clip 2D usa uma resolução temporal mais fina para manter essa duração. O sprite do endpoint ocupa o último tick do clip.

## Limites conhecidos

- Efeitos dependentes de histórico, física, câmera da Game View, Cinemachine ou estado global podem variar entre captures. Para preservar o estado normal de um script de câmera, use a câmera real com a projeção exata. Um efeito que calcula a composição em Update por meio de outra câmera exige configuração própria.
- O ajuste automático inspeciona os instantes selecionados e a geometria disponível na pré-análise. Ele não prevê simulações futuras nem a expansão de um efeito de tela. Adicione margem e verifique as bordas.
- Alterações arbitrárias feitas por código do jogo em assets ou objetos externos à captura continuam sob responsabilidade desses scripts. A cópia temporária separa meshes e materiais dos renderers e evita as alterações mais comuns de scripts de outline. Use a instância ativa apenas quando precisar do estado do jogo.
- O alvo e as páginas têm limites práticos de memória. O limite de um frame é 16.777.216 pixels, também sujeito aos limites da GPU. A leitura é síncrona para manter a correspondência entre pose e frame.
- Reconstrução em dois fundos não recupera de forma geral composição aditiva, fundo com correção de cor não linear ou efeitos diferentes entre os passes. O canal alpha e o preview mostram o resultado que será salvo.

## Arquitetura e testes

| Responsabilidade | Componente |
| --- | --- |
| Janela, presets do projeto e referências na transição | `SpriteBakerWindow`, `SpriteBakerPresets`, `CaptureCoordinator` |
| Agendamento, validação de rig e avaliação | `BakePlan`, `SampleTimes`, `AnimationSampler` |
| Estágio, direções, enquadramento e pivô | `CaptureEnvironment`, `CaptureCameraController`, `DirectionHandler` |
| Fluxos separados e ordem do player loop | `EditModeCaptureSession`, `PlayModeCaptureSession`, `RuntimeCaptureDriver`, `RuntimeCaptureEnd` |
| Renderização URP, leitura e transparência | `SpriteCaptureRenderer`, `AlphaCapture` |
| Paginação, transação, sprites e clips 2D | `SpriteSheetBuilder`, `SpriteAssetImporter`, `AnimationClipGenerator` |

Os drivers rodam em Play Mode dentro do Unity Editor. As assemblies de janela, exportação e testes são específicas do Editor. As assemblies com componentes anexáveis exigem a definição `UNITY_EDITOR`, de modo que também ficam fora dos players Windows e WebGL.

Use **Window > General > Test Runner > EditMode** e filtre por `SpriteBaker.Tests`. Os testes de integração precisam de GPU e do URP Asset ativo. Há um teste que entra em Play Mode para verificar a inicialização de um outline temporário, pós-processamento e exportação. Os testes do cowboy e do cavalo usam os assets deste projeto. Os demais constroem fixtures pequenas em memória.

### Validação neste projeto

O Unity 6000.3.12f1 com Direct3D 11 executou os testes de correspondência de pixels entre preview e PNG, importação e pivô, paginação e ordem, blend shapes, cancelamento, cowboy Humanoid em oito direções e cavalo Generic em 128 × 64. A validação de alpha incluiu um Renderer Feature de contorno em tela e um outline inicializado em Play Mode com pós-processamento, tanto com pose amostrada quanto com reprodução GameTime.

Uma execução separada verificou a ida automática para Play Mode e o retorno ao Edit Mode com o preview, a transparência e a mensagem de conclusão recuperados. A validação de Windows 64 bits e WebGL cobriu a compilação dos scripts dos players e confirmou a exclusão das assemblies do Sprite Baker.
