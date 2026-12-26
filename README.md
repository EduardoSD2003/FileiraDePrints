# Fileira de Prints

Histórico de prints e de textos copiados para Windows, feito para usar junto com o [Flameshot](https://flameshot.org).

- **Print:** captura a tela onde está o mouse. Selecione a área e copie com Ctrl + C.
- **Ctrl + Print:** abre a fileira na parte de baixo da tela, com duas abas:
  - **Prints:** as últimas 50 capturas copiadas pelo Flameshot.
  - **Copiados:** os últimos 50 textos, imagens e arquivos copiados com Ctrl + C.

Clique em um item para copiá-lo de novo. Também dá para salvar ou excluir. Esc fecha.

## Instalar

1. Baixe o `FileiraDePrints.exe` na [página de downloads](https://github.com/EduardoSD2003/FileiraDePrints/releases/latest).
2. Abra o arquivo e clique em **Sim**. Ele explica o que vai fazer antes de começar.
3. Se o Flameshot não estiver instalado, ele é baixado da fonte oficial pelo winget, o instalador de programas do Windows. O Windows vai pedir permissão.
4. Reinicie o computador.

Feito para Windows 10 e 11. O programa não tem assinatura digital, então o Windows pode mostrar um aviso. Se o Controle de Aplicativos Inteligente do Windows 11 estiver ligado, ele pode bloquear o programa. Não desligue essa proteção só por causa dele.

A aba Prints só recebe o que for **copiado** no Flameshot. Capturas apenas salvas em arquivo não entram.

## O que a instalação muda

- Copia o programa para `%LOCALAPPDATA%\Programs\FileiraDePrints`.
- Coloca a Fileira de Prints e o Flameshot para iniciar com o Windows.
- Desliga o uso da tecla Print pela Ferramenta de Captura. `Win + Shift + S` continua funcionando.
- Ativa no Flameshot a opção de capturar a tela onde está o mouse.

Para atualizar, baixe a versão nova e abra. O histórico é mantido.

## Remover

1. Clique com o botão direito no ícone roxo perto do relógio e escolha **Sair**.
2. Desative a Fileira de Prints em Configurações > Aplicativos > Inicialização.
3. Apague a pasta `%LOCALAPPDATA%\Programs\FileiraDePrints`. Isso apaga também o histórico.
4. O Flameshot é removido em Configurações > Aplicativos.
5. Para a tecla Print voltar a abrir a ferramenta do Windows, execute no PowerShell e reinicie:

```powershell
Set-ItemProperty 'HKCU:\Control Panel\Keyboard' PrintScreenKeyForSnippingEnabled 1
```

## Privacidade

O histórico não é enviado para a internet. Ele fica na pasta do programa:

- `prints`: imagens PNG comuns, sem criptografia.
- `copiados`: arquivos criptografados, que só abrem na mesma conta do Windows.

O que os gerenciadores de senha marcam como secreto não é guardado. Senhas copiadas de outros lugares entram como texto comum.

## Compilar

Feche o programa e execute `compilar.cmd`. Ele usa o compilador C# que já vem no Windows.

O Flameshot é um projeto independente, com licença GPLv3. Ele não está incluído aqui.
