# SPDX-License-Identifier: GPL-3.0-or-later
# Copyright (c) 2026 tomctl and contributors
# Makes the letters for the pictures in the README, all made up. Called by screenshots.sh
Add-Type -AssemblyName System.Drawing
$o="$env:TEMP\ed-screenshots"; cd $o; $n="$env:ProgramFiles\NAPS2\NAPS2.Console.exe"
$txt='Lorem ipsum dolor sit amet, consetetur sadipscing elitr, sed diam nonumy eirmod','tempor invidunt ut labore et dolore magna aliquyam erat, sed diam voluptua.','At vero eos et accusam et justo duo dolores et ea rebum. Stet clita kasd'
function Sheet($f,$head,$place,$title,$lines,$paragraphs){ $b=New-Object Drawing.Bitmap 2480,3508; $b.SetResolution(300,300); $g=[Drawing.Graphics]::FromImage($b); $g.TextRenderingHint='AntiAlias'; $g.Clear([Drawing.Color]::White); $k=[Drawing.Brushes]::Black
 $gr=New-Object Drawing.Font 'Arial',20,([Drawing.FontStyle]::Bold); $fe=New-Object Drawing.Font 'Arial',14,([Drawing.FontStyle]::Bold); $no=New-Object Drawing.Font 'Arial',11
 if($head){ $g.DrawString($head,$gr,$k,280,260); $g.FillRectangle([Drawing.Brushes]::SteelBlue,280,390,1920,10) }; if($place){ $g.DrawString($place,$no,$k,1480,700) }; if($title){ $g.DrawString($title,$fe,$k,280,950) }
 $y=1130; $lines|%{ if($_){ $s=$_.Split('|'); $g.DrawString($s[0],$no,$k,280,$y); if($s.Count -gt 1){$g.DrawString($s[1],$no,$k,1800,$y)}; $y+=85 } }; $y+=60; for($a=0;$a -lt $paragraphs;$a++){ $txt|%{ $g.DrawString($_,$no,$k,280,$y); $y+=75 }; $y+=60 }
 $b.Save("$o\$f.jpg",[Drawing.Imaging.ImageFormat]::Jpeg) }
Sheet d1 'Erika Muster' 'Datum: 16.12.2024' 'Betreff: Nebenkostenabrechnung 2023' @('Sehr geehrter Herr Beispiel,','anbei die Abrechnung vom 01.01.2023 bis 31.12.2023.') 5
Sheet d2 '' '' 'Aufstellung, Wohnung 1. OG links' @('Grundsteuer|466,76','Wasser und Abwasser|312,40','Müllabfuhr|148,00','Gebäudeversicherung|221,15','Treppenhausreinigung|180,00') 2
Sheet d3 'Stadtwerke Musterstadt' 'Musterstadt, 5. März 2025' 'Ihre Rechnung' @('Rechnungsnummer|4711','Strom, Februar 2025|58,20','Grundpreis|9,90') 4
Sheet d4 '' '' 'Hinweise' @() 6
Sheet d5 '' '' '' @() 0
Sheet d6 'Hausverwaltung Beispiel' 'Musterstadt, 1. Februar 2025' 'Mietvertrag' @('zwischen Erika Muster und Max Beispiel','','Kaltmiete|640,00','Nebenkosten|180,00') 4
cmd /c b.cmd; if($LASTEXITCODE){exit}
$p=Start-Process "$o\test.exe" -ArgumentList "`"$o`"",'screenshots' -RedirectStandardOutput "$o\out.txt" -WindowStyle Hidden -PassThru; if(-not $p.WaitForExit(50000)){'TIME IS UP';$p.Kill()}; Get-Content out.txt
