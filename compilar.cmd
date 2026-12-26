@echo off
rem Gera FileiraDePrints.exe. Feche o programa pelo icone perto do relogio antes de compilar.
rem Para compilar em outro lugar: compilar.cmd caminho\saida.exe
cd /d "%~dp0"
set SAIDA=%~1
if "%SAIDA%"=="" set SAIDA=FileiraDePrints.exe
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /codepage:65001 /target:winexe /optimize "/out:%SAIDA%" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:Microsoft.VisualBasic.dll /r:System.Security.dll Fileira.cs Abas.cs Copias.cs Instalador.cs
