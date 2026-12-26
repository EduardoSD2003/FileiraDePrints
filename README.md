# Fileira de Prints

Histórico de prints e de textos copiados para Windows, feito para usar junto com o [Flameshot](https://flameshot.org).

Aperte **Ctrl + Print** para abrir a fileira na parte de baixo da tela:

- **Prints:** as últimas 50 capturas copiadas pelo Flameshot.
- **Copiados:** os últimos 50 textos, imagens e arquivos copiados com Ctrl + C.

Clique em um item para copiá-lo de novo. Também dá para salvar ou excluir. Esc fecha.

## Como usar

1. Coloque o `FileiraDePrints.exe` em uma pasta fixa e abra. Um ícone roxo aparece perto do relógio.
2. Para iniciar com o Windows, aperte `Win + R`, digite `shell:startup` e coloque um atalho do programa na pasta que abrir.

Funciona no Windows 10 e 11, sem instalar mais nada. O programa não tem assinatura digital, então o Windows pode mostrar um aviso ou bloqueá-lo.

A aba Prints só recebe o que for **copiado** no Flameshot. Capturas apenas salvas em arquivo não entram.

## Privacidade

Nada é enviado para a internet. Os dados ficam na pasta do programa:

- `prints`: imagens PNG comuns, sem criptografia.
- `copiados`: arquivos criptografados, que só abrem na mesma conta do Windows.

O que os gerenciadores de senha marcam como secreto não é guardado. Senhas copiadas de outros lugares entram como texto comum.

## Compilar

Feche o programa e execute `compilar.cmd`. Ele usa o compilador C# que já vem no Windows.
