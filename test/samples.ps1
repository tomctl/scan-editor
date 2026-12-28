# SPDX-License-Identifier: GPL-3.0-or-later
# Copyright (c) 2026 tomctl and contributors
# Makes the letters for the sample PDFs, all made up. Called by samples.sh
Add-Type -AssemblyName System.Drawing
$o="$env:TEMP\ed-samples"; cd $o; $z=New-Object Random 3
$t1='Bitte prüfen Sie die Angaben und melden Sie sich bei uns, wenn etwas nicht stimmt.','Der Betrag ist bis zum Ende des Monats auf das unten genannte Konto zu zahlen.','Bei Fragen erreichen Sie uns von Montag bis Freitag zwischen 9 und 16 Uhr.'
$t2='Diese Seite gehört zu dem Schreiben auf der Vorderseite und ist nur zusammen gültig.','Die Unterlagen können nach Absprache in unserem Büro eingesehen werden.','Wir haben die Kosten nach der Fläche der Wohnung auf alle Mieter verteilt.'
# turn: 0/90/180, skew: degrees
function Sheet($f,$head,$place,$title,$lines,$text,$turn,$skew,$foot){ $b=New-Object Drawing.Bitmap 2480,3508; $b.SetResolution(300,300); $g=[Drawing.Graphics]::FromImage($b); $g.TextRenderingHint='AntiAlias'; $g.Clear([Drawing.Color]::FromArgb(250,250,247)); $k=[Drawing.Brushes]::Black
 $g.TranslateTransform(1240,1754); $g.RotateTransform($skew); $g.TranslateTransform(-1240,-1754); $gr=New-Object Drawing.Font 'Arial',20,([Drawing.FontStyle]::Bold); $fe=New-Object Drawing.Font 'Arial',14,([Drawing.FontStyle]::Bold); $no=New-Object Drawing.Font 'Arial',11
 if($head){ $g.DrawString($head,$gr,$k,280,260); $g.FillRectangle([Drawing.Brushes]::SteelBlue,280,390,1920,10); $g.DrawString("Max Beispiel`nMusterweg 1`n12345 Musterstadt",$no,$k,280,560) }; if($place){ $g.DrawString($place,$no,$k,1480,560) }; if($title){ $g.DrawString($title,$fe,$k,280,950) }
 $y=1130; $lines|%{ if($_){ $s=$_.Split('|'); $g.DrawString($s[0],$no,$k,280,$y); if($s.Count -gt 1){$g.DrawString($s[1],$no,$k,1800,$y)}; $y+=85 } }; $y+=60; $text|%{ $g.DrawString($_,$no,$k,280,$y); $y+=80 }
 if($title){ $g.DrawString('Beispiel zum Ausprobieren, alle Angaben sind erfunden',$no,[Drawing.Brushes]::Gray,280,3250) }
 if($foot){ $g.DrawString($foot,$no,$k,280,3130) }
 $g.Dispose(); if($turn){ $b.RotateFlip("Rotate$($turn)FlipNone") }; $b.Save("$o\$f.jpg",[Drawing.Imaging.ImageFormat]::Jpeg); $b.Dispose() }
if(Test-Path big.txt){
# 120 pages: letters with 1 to 4 sheets. order.txt = what is on each page, for checking
$letters=@('Hausverwaltung Beispiel','Nebenkostenabrechnung 2023','Heizung'),@('Stadtwerke Musterstadt','Ihre Rechnung','Strom'),@('Finanzamt Musterstadt','Bescheid für 2023 über Einkommensteuer','Einkommen'),@('Autohaus Muster GmbH','Rechnung für die Inspektion','Arbeitszeit'),
 @('Musterversicherung AG','Beitragsrechnung zur Hausratversicherung','Beitrag'),@('Zahnarztpraxis Beispiel','Rechnung über die Behandlung','Füllung'),@('Musterbank eG','Kontoauszug zum Girokonto','Buchung'),@('Möbelhaus Muster','Lieferschein und Rechnung','Regal'),
 @('Gemeinde Musterstadt','Bescheid über Grundsteuer','Grundstück'),@('Telefon Muster GmbH','Ihre Mobilfunkrechnung','Gespräche'),@('Musterschule','Einladung zum Elternabend','Klasse'),@('Handwerker Beispiel','Angebot für neue Fenster','Fenster')
$sheets=1,2,1,3,1,1,2,4,1,2,1,1; $months='Januar','Februar','März','April','Mai','Juni','Juli','August','September','Oktober','November','Dezember'
$order=@(); $n=0; $nr=0
while($n -lt 120){ $b=$letters[$nr%12]; $pages=[Math]::Min(2*$sheets[$nr%12],120-$n); $nr++; $blank=$nr%2 -eq 1
 $printed=$pages; if($blank){$printed--}; $upsideDown=$nr%5 -eq 0
 1..$pages|%{ $s=$_; $n++; $f='g{0:000}' -f $n
  if($s -gt $printed){ Sheet $f '' '' '' @() @() 0 0 ''; $order+='blank' }
  else{ $turn=0; if($upsideDown){$turn=180}elseif($nr%9 -eq 0){$turn=90}; $skew=0; if($z.Next(5) -lt 2){$skew=[Math]::Round($z.NextDouble()*5-2.5,1)}
   $lines=1..$z.Next(4,12)|%{ "$($b[2]), Posten $_|$($z.Next(5,900)),$('{0:00}' -f $z.Next(100))" }; $head='';$place='';$title="Anlage zu: $($b[1])"
   if($s -eq 1){ $head=$b[0]; $place="Musterstadt, $($z.Next(1,28)). $($months[$z.Next(12)]) $($z.Next(2023,2026))"; $title=$b[1]; $lines=@("Rechnungsnummer|$($z.Next(10000,99999))")+$lines }
   $text=$t1; if($s%2 -eq 0){$text=$t2}; Sheet $f $head $place $title $lines $text $turn $skew "Brief $nr, Seite $s von $printed"; $order+="$nr/$s" } } }
$order|Set-Content order.txt
}else{
Sheet a1 'Hausverwaltung Beispiel' 'Datum: 16.12.2024' 'Betreff: Nebenkostenabrechnung 2023' @('Sehr geehrter Herr Beispiel,','anbei die Abrechnung vom 01.01.2023 bis 31.12.2023.') ($t1+$t2) 0 1.5
Sheet a2 '' '' 'Aufstellung der Kosten' @('Grundsteuer|466,76','Wasser und Abwasser|312,40','Müllabfuhr|148,00','Gebäudeversicherung|221,15') $t2 180 0
Sheet b1 'Stadtwerke Musterstadt' 'Musterstadt, 5. März 2025' 'Ihre Rechnung' @('Rechnungsnummer|4711','Strom, Februar 2025|58,20','Grundpreis|9,90','Gesamtbetrag|68,10') $t1 0 -2.5
Sheet blank '' '' '' @() @() 0 0
Sheet c1 'Finanzamt Musterstadt' 'Musterstadt, 3. Februar 2025' 'Bescheid für 2023 über Einkommensteuer' @('Festgesetzte Steuer|2.140,00','Bereits gezahlt|2.300,00','Erstattung|160,00') $t1 90 0
Sheet c2 '' '' 'Erläuterungen zum Bescheid' @() ($t1+'Der Bescheid ist ohne Unterschrift gültig. Bitte bewahren Sie ihn auf.') 0 1
Sheet d1 'Autohaus Muster GmbH' 'Datum: 20.01.2025' 'Rechnung für die Inspektion' @('Rechnungsnummer|2025-17','Inspektion mit Ölwechsel|189,00','Bremsflüssigkeit|45,00','Gesamtbetrag|234,00') $t1 180 0
Sheet d2 '' '' 'Geprüfte Teile' @('Bremsen vorn und hinten|in Ordnung','Licht und Hupe|in Ordnung','Reifen|bald wechseln') $t1 180 -1
}
cmd /c b.cmd; if($LASTEXITCODE){exit}
$p=Start-Process "$o\test.exe" -ArgumentList "`"$o`"",'samples' -RedirectStandardOutput "$o\out.txt" -WindowStyle Hidden -PassThru; if(-not $p.WaitForExit(135000)){'TIME IS UP';$p.Kill()}; Get-Content out.txt
