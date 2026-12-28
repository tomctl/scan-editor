# SPDX-License-Identifier: GPL-3.0-or-later
# Copyright (c) 2026 tomctl and contributors
# Makes the pages and PDFs for the tests, builds and starts all parts side by side. Called by run.sh
$t0=Get-Date; Add-Type -AssemblyName System.Drawing
$o=$PSScriptRoot; mkdir "$o\target" -Force|Out-Null; cd $o
function Sheet($f,$t,$kind){ $b=New-Object Drawing.Bitmap 2480,3508; $b.SetResolution(300,300); $g=[Drawing.Graphics]::FromImage($b); $g.Clear([Drawing.Color]::FromArgb(246,246,243))
 $big=New-Object Drawing.Font 'Arial',60; $kl=New-Object Drawing.Font 'Arial',10
 if($kind -eq 'full'){ $g.DrawString($t,$big,[Drawing.Brushes]::Black,400,500); 1..20|%{$g.DrawString('Lorem ipsum dolor sit amet consetetur',$kl,[Drawing.Brushes]::Black,400,900+$_*60)} }
 if($kind -eq 'short'){ $g.DrawString('Seite 4 von 6',$kl,[Drawing.Brushes]::Black,1100,3200) }
 if($kind -eq 'blank'){ # text showing through, punch holes, shadow at the edge, dust
  $h=New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(222,222,220)); 1..20|%{$g.DrawString('Lorem ipsum dolor sit amet',$big,$h,300,300+$_*130)}
  $g.FillEllipse([Drawing.Brushes]::Black,80,1250,70,70);$g.FillEllipse([Drawing.Brushes]::Black,80,2200,70,70);$g.FillRectangle([Drawing.Brushes]::DimGray,0,0,2480,30);$g.FillEllipse([Drawing.Brushes]::Black,1200,1500,8,8)}
 $b.Save("$o\$f.jpg",[Drawing.Imaging.ImageFormat]::Jpeg);$g.Dispose();$b.Dispose()}
Sheet v1 'S1' full; Sheet v2 'S3' full; Sheet v3 'S5' full; Sheet r1 '' blank; Sheet r2 '' short; Sheet r3 'S2' full
$n="$env:ProgramFiles\NAPS2\NAPS2.Console.exe"
& $n -n 0 -i 'v1.jpg;v2.jpg;v3.jpg' -o v.pdf -f; & $n -n 0 -i 'r1.jpg;r2.jpg;r3.jpg' -o r.pdf -f; & $n -n 0 -i 'r1.jpg;r2.jpg' -o r2.pdf -f
& $n -n 0 -i 'v.pdf;r.pdf' -o all.pdf -f; 'not a pdf' | Set-Content broken.pdf
function Letter($f,$lines){ $b=New-Object Drawing.Bitmap 2480,3508; $b.SetResolution(300,300); $g=[Drawing.Graphics]::FromImage($b); $g.Clear([Drawing.Color]::White); $ft=New-Object Drawing.Font 'Arial',11; $y=300; $lines|%{ $p=$_.Split('>'); $g.DrawString($p[-1],$ft,[Drawing.Brushes]::Black,$(if($p.Count -gt 1){1500}else{300}),$y); $y+=110 }; $b.Save("$o\$f.jpg",[Drawing.Imaging.ImageFormat]::Jpeg) }
Letter 'b1' @('>Erika und Max Muster','>Telefon: 01234-567','Herr','Hans Beispiel','>Datum: 16.12.2024','Betreff: Nebenkostenabrechnung 2023','anliegend erhalten Sie die Abrechnung vom 01.01.2023 bis 31.12.2023.','Bitte zahlen Sie bis zum 31.12.2024.')
Letter 'b2' @('Neben-/Betriebskostenabrechnung','Mieternummer/Geschoss: 4 / OG Links','Grundsteuer 466,76')
Letter 'b3' @('Stadtwerke Musterstadt GmbH','>Musterstadt, 5. März 2025','Ihre Rechnung','Rechnungsnummer 4711','Leistung vom 01.02.2025 bis 28.02.2025')
Letter 'b4' @('Stadtwerke Musterstadt GmbH','>Musterstadt, 4. April 2025','Ihre Rechnung','Rechnungsnummer 4892','Leistung vom 01.03.2025 bis 31.03.2025')
Letter 'e1' @('Example Energy Ltd','>Sampletown, March 5, 2025','Dear Mr Sample,','Subject: Invoice','Please find below your electricity costs for the period from','February 1, 2025 to February 28, 2025.','The total amount is due by March 19, 2025.','Yours sincerely')
& $n -n 0 -i 'b1.jpg;b2.jpg;b3.jpg' -o letters.pdf -f
$t1=Get-Date; cmd /c b.cmd; if($LASTEXITCODE){exit}; $t2=Get-Date
$ps=Get-Content parts.txt|%{ $p=Start-Process "$o\test.exe" -ArgumentList "`"$o`"",$_ -RedirectStandardOutput "$o\$_.txt" -RedirectStandardError "$o\$_.err" -WindowStyle Hidden -PassThru; $null=$p.Handle; $p|Add-Member Part $_ -PassThru }
$ps|%{ if(-not $_.WaitForExit(140000)){"TIME IS UP";$_.Kill()} }
"pages {0:0} s, build {1:0} s" -f ($t1-$t0).TotalSeconds,($t2-$t1).TotalSeconds
$ps|%{ "took {0} {1:0} s" -f $_.Part,($_.ExitTime-$_.StartTime).TotalSeconds }
