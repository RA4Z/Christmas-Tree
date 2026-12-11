# Garland Christmas Tree

Reconstrução em C# para Windows a partir de `GarlandChristmasTree.exe`, um aplicativo Delphi/VCL de 32 bits.

## Baixar e executar

Para baixar uma versão já compilada, consulte as [Releases do GitHub](https://github.com/RA4Z/Christmas-Tree/releases). Para obter a versão deste código, veja **Compilar** abaixo. O aplicativo é portátil e vem em um único executável. Abra-o na pasta onde ele foi salvo. A árvore aparece no canto inferior direito na primeira execução. Arraste-a com o botão esquerdo e use o botão direito para abrir o menu.

Se estiver usando um ZIP antigo, escolha **Extrair Tudo** no Explorador e abra o executável na pasta extraída. Se o arquivo desaparecer depois de baixar ou extrair, consulte **Segurança do Windows → Proteção contra vírus e ameaças → Histórico de proteção**. Em um computador gerenciado, encaminhe a mensagem e o nome da detecção à equipe de TI. A versão atual não tem assinatura digital.

No modo automático, o aplicativo sorteia uma espera de 5 a 20 minutos na abertura e depois que cada cena termina. Ao fim da espera, sorteia uma das cenas disponíveis. Na cena da árvore, o Grinch derruba a árvore e rouba um presente, e os elfos arrumam tudo. Na cena das luzes, ele derruba o cordão e a rena pendura as lâmpadas de volta. Quando a neve está ligada, o sorteio também pode montar um boneco de neve. Um elfo põe o chapéu nele, e o boneco sai andando e deixa pegadas. Se houver outro monitor com neve, ele atravessa para lá.

Na **Perseguição do cursor**, o Grinch corre atrás do ponteiro por até 10 segundos. Se alcançar, ele arrasta o ponteiro real por alguns segundos até o Papai Noel devolvê-lo em um presente. **Esc** para a cena e solta o ponteiro. Se você escapar, o Grinch fica ofegante e desiste. Inicie a cena pelo menu **Grinch** ou marque **Sortear perseguição do cursor** para incluí-la no modo automático.

Quando o Papai Noel devolve o ponteiro, a seta normal do Windows fica natalina por 30 segundos. Os cursores de texto e de redimensionamento continuam disponíveis. O aplicativo restaura a seta anterior ao fim do tempo ou ao fechar.

O cordão pisca na borda superior de cada monitor e usa o tamanho pequeno por padrão. Clique com o botão direito na árvore e abra **Christmas Lights** para ligar ou desligar as luzes e ajustar **Size** e **Speed**. O cordão deixa os cliques passarem para as janelas atrás dele.

Abra **Painel de controle** pelo menu da árvore ou pelo ícone na área de notificação do Windows. Escolha um monitor para a árvore, deixe a posição automática ou oculte a árvore. Na tabela, marque separadamente os monitores que devem receber neve e luzes. A cena do cordão percorre somente os monitores marcados para luzes.

No mesmo painel, ajuste **Tamanho da árvore (%)** entre 50% e 200% e clique em **Salvar**. O padrão é 100%, e a cena do Grinch na árvore acompanha a escala escolhida.

Em **Espaçamento das luzes (%)**, 100% mantém a distância original. Escolha entre 75% e 300%. Valores maiores afastam as lâmpadas e reduzem sua quantidade, inclusive durante a cena do cordão.

Se o aplicativo já estiver aberto na sua sessão do Windows, abrir o executável de novo chama o painel de controle da instância que já está rodando.

A neve começa ligada por padrão. Você pode desligá-la ou ajustar a quantidade, o tamanho, a velocidade e o vento no painel. O vento negativo sopra à esquerda, o positivo à direita. **Acumular neve na base dos monitores** deixa os flocos formarem uma camada que derrete aos poucos e fornece neve para o boneco. A neve permite clicar nas janelas por baixo.

**Identificar monitores** mostra por três segundos, no centro de cada tela, o número usado na tabela. A opção **Pausar efeitos no monitor em tela cheia** vem ativada. Na bandeja, **Pausar por 30 minutos** esconde os efeitos em todas as telas. Use **Retomar efeitos** para voltar antes.

**Modo econômico da neve** baixa o limite de atualização de aproximadamente 30 para 15 quadros por segundo e usa 60% da quantidade configurada. A velocidade de queda continua baseada no tempo decorrido. Em medições de 7 segundos com a cena da árvore ativa, o tempo gasto desenhando a neve caiu de 65 para 29 ms por segundo em uma superfície de 1080p e de 211 para 100 ms por segundo em uma superfície de 4K. A memória privada adicional ficou em torno de 19 MiB em 1080p e 42 MiB em 4K nos dois modos. O uso total de CPU variou entre as execuções. Para repetir a medição, rode `measure-snow.ps1` em um PowerShell novo para cada combinação de resolução e modo.

No menu **Grinch**, use **Play now**, **Play lights scene** ou **Cena do boneco de neve** para assistir na hora. Desmarque **Repeat automatically (5–20 min)** para iniciar as cenas somente pelo menu.

## Compilar

Para compilar, abra o PowerShell nesta pasta e execute o script:

```powershell
.\build.ps1
```

O script usa o compilador do .NET Framework 4.x instalado no Windows e incorpora as imagens ao executável. Depois da compilação, abra `dist\ChristmasTree.exe`.

O script `package.ps1` gera o executável, o ZIP e `SHA256SUMS.txt` a partir da mesma compilação e verifica o executável dentro do ZIP. O GitHub Actions publica os três arquivos quando uma tag `v*` é enviada ao repositório.

Em um Windows com o SignTool do SDK e um certificado de assinatura confiável no repositório do usuário, `package.ps1 -SigningThumbprint <impressão digital>` assina e valida o executável antes de criar o ZIP. A publicação automática gera arquivos sem assinatura enquanto o repositório estiver sem uma credencial de assinatura configurada.

## Arquivos

- `Program.cs` implementa a janela, os menus e a leitura e gravação das preferências no Registro do Windows.
- `TreeArtwork.cs` recompõe a árvore e os efeitos com os quadros extraídos. O temporizador de 40 ms, os intervalos das luzes e o movimento das partículas vêm da análise do executável.
- `LayeredWindow.cs` implementa a janela Win32 com transparência por pixel.
- `GrinchScene.cs` controla a sequência. `GrinchSprites.cs` calcula as passadas a partir da distância percorrida e mantém os pés apoiados no chão. `TreePresents.cs` separa os presentes da imagem original para que eles possam se mover.
- `SceneFrameClock.cs` usa um temporizador de alta resolução do Windows durante a cena, com um intervalo de 16 ms. Em sistemas sem esse recurso, a cena usa o temporizador do Windows Forms.
- `ChristmasLights.cs` reimplementa os padrões e velocidades de `ChristmasGarlandLight.exe` em C#. Os 72 arquivos `assets/lights-*.png` são imagens extraídas do formulário Delphi do executável fornecido no ZIP.
- `LightsScene.cs` organiza a travessia entre monitores pela posição de suas bordas e usa o mesmo percurso para a queda e a reposição das luzes.
- `DesktopSettingsForm.cs` configura os monitores e a neve. `DesktopSnow.cs` renderiza os flocos e o acúmulo por monitor.
- `assets\` contém 29 PNGs e o ícone extraídos do executável.
- `TfrmMain.dfm` é o recurso binário original do formulário Delphi. `TfrmMain.txt` apresenta o conteúdo em texto com referências aos PNGs.

A reconstrução lê as opções e a posição salvas pelo aplicativo original. A inicialização com o Windows precisa ser ativada no menu da versão recuperada e usa uma entrada própria no Registro.

Os arquivos Delphi de implementação e projeto (`.pas` e `.dpr`) não estavam no executável. A versão em C# usa controles do Windows Forms e seu próprio gerador aleatório para as animações.
