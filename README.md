# Garland Christmas Tree

Reconstrução em C# para Windows a partir de `GarlandChristmasTree.exe`, um aplicativo Delphi/VCL de 32 bits.

## Baixar e executar

Baixe [ChristmasTree.exe para Windows](https://github.com/RA4Z/Christmas-Tree/releases/latest/download/ChristmasTree.exe) e abra o arquivo na pasta onde ele foi salvo, como **Downloads**. O aplicativo é portátil e vem em um único executável. A árvore aparece no canto inferior direito na primeira execução. Arraste-a com o botão esquerdo e use o botão direito para abrir o menu.

Se estiver usando um ZIP antigo, escolha **Extrair Tudo** no Explorador e abra o executável na pasta extraída. Se o arquivo desaparecer depois de baixar ou extrair, consulte **Segurança do Windows → Proteção contra vírus e ameaças → Histórico de proteção**. Em um computador gerenciado, encaminhe a mensagem e o nome da detecção à equipe de TI. A versão atual não tem assinatura digital.

O Grinch aparece a cada 15 minutos por padrão. Ele chuta e derruba a árvore, dá uma gargalhada, pega um presente e sai correndo. Três elfos chegam pelo lado oposto. Dois erguem a árvore enquanto o terceiro devolve o presente. Eles vão embora depois de arrumar tudo.

No menu **Grinch**, use **Play now** para assistir imediatamente, **Repeat every** para escolher 1, 3, 5 ou 15 minutos, ou desmarque **Repeat automatically** para tocar a cena somente quando quiser. Ao atualizar, o antigo intervalo de 1 minuto passa para 15 minutos. As escolhas de 3 ou 5 minutos continuam valendo.

## Compilar

Para compilar, abra o PowerShell nesta pasta e execute o script:

```powershell
.\build.ps1
```

O script usa o compilador do .NET Framework 4.x instalado no Windows e incorpora as imagens ao executável. Depois da compilação, abra `dist\ChristmasTree.exe`.

## Arquivos

- `Program.cs` implementa a janela, os menus e a leitura e gravação das preferências no Registro do Windows.
- `TreeArtwork.cs` recompõe a árvore e os efeitos com os quadros extraídos. O temporizador de 40 ms, os intervalos das luzes e o movimento das partículas vêm da análise do executável.
- `LayeredWindow.cs` implementa a janela Win32 com transparência por pixel.
- `GrinchScene.cs` controla a sequência. `GrinchSprites.cs` calcula as passadas a partir da distância percorrida e mantém os pés apoiados no chão. `TreePresents.cs` separa os presentes da imagem original para que eles possam se mover.
- `SceneFrameClock.cs` usa um temporizador de alta resolução do Windows durante a cena, com um intervalo de 16 ms. Em sistemas sem esse recurso, a cena usa o temporizador do Windows Forms.
- `assets\` contém 29 PNGs e o ícone extraídos do executável.
- `TfrmMain.dfm` é o recurso binário original do formulário Delphi. `TfrmMain.txt` apresenta o conteúdo em texto com referências aos PNGs.

A reconstrução lê as opções e a posição salvas pelo aplicativo original. A inicialização com o Windows precisa ser ativada no menu da versão recuperada e usa uma entrada própria no Registro.

Os arquivos Delphi de implementação e projeto (`.pas` e `.dpr`) não estavam no executável. A versão em C# usa controles do Windows Forms e seu próprio gerador aleatório para as animações.
