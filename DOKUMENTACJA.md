# Animal Xenogerms: dokumentacja

Mod do RimWorld 1.7. Zwierzęta dostają ten sam system genów co ludzie: można im wszczepiać ksenogermy, rodzą się
z genami swojego gatunku, dziedziczą geny po rodzicach, a geny działają na nich tak samo jak na ludziach, o ile
mają sens na zwierzęcym ciele.

Ten plik opisuje, co mod robi z punktu widzenia gracza. Opis techniczny (pliki, klasy, patche) jest w
[README.md](README.md).

## Spis treści

1. [Wymagania i zgodność](#1-wymagania-i-zgodność)
2. [Podstawy: geny u zwierząt](#2-podstawy-geny-u-zwierząt)
3. [Co geny robią u zwierząt](#3-co-geny-robią-u-zwierząt)
4. [Dziedziczenie](#4-dziedziczenie)
5. [Geny naturalne gatunków](#5-geny-naturalne-gatunków)
6. [Umaszczenia](#6-umaszczenia)
7. [Ustawienia moda](#7-ustawienia-moda)
8. [Narzędzia dla ciekawych](#8-narzędzia-dla-ciekawych)
9. [Wydajność](#9-wydajność)
10. [Ograniczenia i plany](#10-ograniczenia-i-plany)

---

## 1. Wymagania i zgodność

**Wymagane:** RimWorld 1.7, Biotech, Harmony.

**Opcjonalne.** Mod działa bez nich, ale gdy są włączone, korzysta z ich genów albo mechanik:

| Mod | Co dochodzi |
|---|---|
| Vanilla Expanded Framework | powoływanie zwierząt z pilotem, geny mięsa, skóry i krwi |
| Vanilla Psycasts Expanded | psycasty u zwierząt z psylinkiem |
| Big and Small | geny rozmiaru, pilota, produkcji (czekolada, galaretka), mnogich miotów |
| Alpha Genes | jajorodność, pack mule, odporność na odmrożenia, geny krwi i skóry |
| VRE Saurid | jajorodność (Oviparous) |
| VRE Pigskin | pork flesh i pigskin u świń |
| VRE Insector, VFE Insectoids 2 | geny owadzie dla insektoidów |
| Vanilla Gravship Expanded 2 | sealed exoskeleton dla insektoidów |
| Goji's Misc Genes | hibernacja, torby policzkowe, route memory |
| Lions and Tigers | geny kocie |
| VQE Ancients, VRE Archon, VRE Fungoid | geny uczenia i charakteru |

**Konflikt:** Better Gene Inheritance podmienia to samo losowanie genów przy poczęciu co ten mod. Nie należy
używać obu naraz; w logu pojawia się wtedy ostrzeżenie.

---

## 2. Podstawy: geny u zwierząt

### Wszczepianie

Ksenogerm wszczepia się zwierzęciu zwykłą operacją „Implant xenogerm". Operacja pojawia się na zwierzęciu tylko
wtedy, gdy na mapie jest ksenogerm zgodny ze zwierzętami, a okno wyboru pokazuje tylko takie.

### Które geny są zgodne

Ksenogerm jest zgodny ze zwierzętami, jeśli każdy jego gen jest zgodny. Mod ocenia każdy gen automatycznie,
także geny z innych modów:

- **Zgodne:** geny statystyk, zdrowia, temperatury, odporności, metabolizmu, starzenia, kolor włosów (zmienia
  sierść), bezpieczne zdolności oraz wszystko, co opisują dalsze rozdziały.
- **Niezgodne:** wygląd ludzkiego ciała (skóra, głowa, uszy, ogony, futro), głos, umiejętności i pasje,
  potrzeby, hemogen i inne zasoby, zdolności wymagające człowieka, mechaniki innych modów, których mod nie zna.

### Gdzie to widać

- **Łapka** w rogu każdego zgodnego genu (da się wyłączyć w ustawieniach).
- **Dymek i karta genu** mówią, czy gen jest zgodny, dlaczego nie, i co konkretnie robi u zwierzęcia.
- **Asembler genów** pokazuje pod nazwą ksenotypu, czy składany ksenogerm jest zgodny, a dymek wymienia geny,
  które przeszkadzają.
- **Opis ksenogermu i genepacka** na mapie zawiera tę samą informację.
- **Zakładka Genes** pojawia się na każdym zwierzęciu, które ma geny.

---

## 3. Co geny robią u zwierząt

### Statystyki i zdrowie

Działają jak u ludzi: prędkość, temperatury, odporność na toksyny, gojenie, odporność na choroby, ból,
mnożniki obrażeń, krzepnięcie krwi i podobne.

### Wiek

Geny liczą wiek w latach człowieka. U zwierząt wiek jest przeliczany proporcjonalnie do długości życia
gatunku: muffalo żyjące 15 lat w wieku 7,5 roku liczy się jak 40-letni człowiek. Dotyczy to genów w rodzaju
Ageless, genów aktywnych od pewnego wieku i krzywych rozmiaru (Endless Growth).

### Cechy i rozmiar

Zwierzęta nie mają cech charakteru. Gen, który wymusza cechę zmieniającą tylko statystyki (Tough, Delicate,
Large z Big and Small), nakłada te statystyki bezpośrednio. Geny rozmiaru z Big and Small zmieniają też
wielkość zwierzęcia na ekranie; siłę tego efektu ustawia suwak w opcjach.

### Kolor sierści i wełny

Gen koloru włosów przemalowuje sierść zwierzęcia na ten kolor z zachowaniem cieniowania, więc ciemne zwierzę
może stać się jasne. Kolor zastępuje zabarwienie gatunku: biały gen daje białego grizzly.

Wełna strzyżona z takiego zwierzęcia ma kolor genu i przenosi go na ubrania oraz meble z tkaniny. Wełna
w różnych kolorach nie łączy się w stosy. Naturalne umaszczenia gatunku (rozdział 6) wełny nie barwią.

![Geny koloru na muffalo i na gatunkach z zabarwianą teksturą](docs/screenshots/recolor.jpg)

### Zdolności

Geny ze zdolnościami (fire spew, foam spray, acid spray, piercing spine, skoki, zionięcia) działają
u zwierząt. Zwierzę używa ich samo, gdy walczy: broniąc pana albo w szale. Ręczne celowanie wymaga powołania
zwierzęcia, a sama zdolność powołania nie daje. Koszt w hemogenie zwierzę płaci z paska głodu.

### Mięso, skóra i krew

Geny mięsa i skóry (pork flesh, pigskin, insect flesh i inne) zmieniają to, co zwierzę daje po uboju. Geny krwi
zmieniają kolor i rodzaj krwi.

### Tresura, oswajanie, wybieg, szał

Geny uczenia, pamięci i charakteru nie mają u zwierząt czego zmieniać w umiejętnościach, więc działają na to,
co zwierzęta mają zamiast nich.

| Gen | Mod | Tresura | Zapominanie | Tresowalność | Inne |
|---|---|---|---|---|---|
| quick study | vanilla | +50% | 1,5× wolniej | | |
| slow study | vanilla | −50% | 2× szybciej | | |
| high grey matter | VRE Insector | +50% | 1,5× wolniej | +1 poziom | |
| low grey matter | VRE Insector | −50% | 2× szybciej | −1 poziom | |
| genius | VQE Ancients | +100% | 2× wolniej | +1 poziom | |
| solid grey matter | VRE Insector | brak nauki | nie zapomina | | |
| no study | VRE Fungoid | brak nauki | nie zapomina | | |
| incapable of learning | Big and Small | brak nauki | nie zapomina | | |
| eidetic memory | Big and Small | | nie zapomina | | |
| very simple mind | Big and Small | −50% | | −2 poziomy | |
| dead calm | vanilla | | | | bez wybiegu, bez szału |
| serene | VQE Ancients | | | | bez wybiegu, bez szału |
| dormant | VRE Insector | | | | bez wybiegu, bez szału |
| route memory | Goji | | | | bez wybiegu |
| kind instinct | vanilla | +25% | | | oswajanie +25%, bez szału |
| coward | VRE Pigskin | | | | oswajanie +25%, szał ×0,5 |
| aggressive | vanilla | −25% | | | oswajanie −25%, szał ×2 |
| hyper-aggressive | vanilla | −50% | | | oswajanie −50%, szał ×4 |
| extremely aggressive | VRE Archon | −50% | | | oswajanie −50%, szał ×4 |
| volatile | VRE Insector | −50% | | | oswajanie −50%, szał ×4 |

Objaśnienia:

- **Tresura** to szansa powodzenia każdej próby tresowania.
- **Zapominanie** to tempo zaniku wytresowanych umiejętności i oswojenia.
- **Tresowalność** ma trzy poziomy: none (samo oswojenie), intermediate (posłuszeństwo i wypuszczanie),
  advanced (ratowanie rannych i noszenie rzeczy). Muffalo z high grey matter może się nauczyć posłuszeństwa.
- **Brak nauki:** zwierzę nie nauczy się niczego nowego, ale zachowuje to, co umiało przed wszczepieniem.
- **Bez wybiegu:** zwierzę nie wędruje i może chodzić po strefie jak pies.
- **Szał** to szansa, że zranione zwierzę zaatakuje tego, kto je zranił.

Kilka genów naraz łączy się: mnożniki się mnożą, poziomy sumują.

### Mnogie mioty

Geny multiple offspring (średnio ×2,2) i litter offspring (średnio ×4,7) z Big and Small mnożą naturalny miot
matki. Mnożnik jest losowany przy każdym porodzie. Działa to na poród, na jaja ssaka z jajorodnością i na
zniesienie zapłodnionych jaj u ptaków. Jaj do jedzenia gen nie mnoży. Liczy się tylko gen matki.

### Jajorodność u ssaków

Zwierzę żyworodne z genem jajorodności (Oviparous z VRE Saurid albo Egg laying z Alpha Genes) znosi jaja
własnego gatunku zamiast rodzić:

- samica nosi ciążę przez pierwsze 20% czasu, potem znosi tyle jaj, ile liczyłby miot;
- jaja wylęgają się po pozostałym czasie ciąży i potrzebują 0–50°C, jak zwykłe zapłodnione jaja;
- jest jeden typ jaja dla wszystkich gatunków, w grze nazywa się np. „jajo: muffalo (zapł.)";
- jajo pamięta oboje rodziców i ich geny, więc młode dziedziczy normalnie.

### Pilot w zwierzęciu

Geny Pilotable, Second-skin pilotable, Operator required i Operator assistable z Big and Small działają na
zwierzętach. Kolonista wsiada z menu pod prawym przyciskiem, jeśli się mieści. Zwierzę z genem Pilotable albo
Operator required jest bez pilota nieprzytomne. Z Vanilla Expanded Framework zwierzę z pilotem w środku można
powoływać, a przycisk na zwierzęciu wysadza pilota.

### Psycasty

Z Vanilla Psycasts Expanded zwierzę z psylinkiem (np. z genu innate psylink z Alpha Genes) ma zakładkę psycastów
i rzuca je samo w walce albo na rozkaz, gdy jest powołane. Zwierzęta nie medytują, więc psyfocus odnawia im się
sam: wolno cały czas i szybciej we śnie. Psycasty, które nie działają ze zwierzęcym rzucającym, są dla zwierząt
wyłączone.

---

## 4. Dziedziczenie

Jedna reguła dla ludzi i zwierząt:

| Sytuacja | Szansa, że dziecko dostanie gen |
|---|---|
| gen mają oboje rodzice (wrodzony albo z ksenogermu, w dowolnej kombinacji) | 100% |
| gen wrodzony ma jedno z rodziców | 50% |
| gen z ksenogermu ma jedno z rodziców | 0% |

Dziecko dostaje każdy odziedziczony gen jako wrodzony. Geny archite nie są dziedziczone.

- **Ludzie:** kolor skóry, zapasowy kolor włosów i gen Inbred działają jak w vanilli.
- **Zwierzęta żyworodne:** geny losują się przy kryciu; każde młode w miocie losuje osobno. Inbred u zwierząt
  nie występuje.
- **Jaja:** zapłodnione jajo zapamiętuje geny obojga rodziców w chwili zniesienia, więc ich śmierć niczego nie
  zmienia. Jaja od rodziców o różnych genach nie łączą się w stos.

---

## 5. Geny naturalne gatunków

Każde zwierzę rodzi się z genami opisującymi jego gatunek, jako genami wrodzonymi: ptaki z jajorodnością,
zwierzęta arktyczne z tolerancją zimna, szybkie z szybkim biegiem.

### Zasady

- **Geny są aktywne, a statystyki zostają jak w vanilli.** Każde zwierzę ma ukrytą korektę bazy, która jest
  dokładną odwrotnością jego genów naturalnych. Muffalo ma gen −20°C i korektę +20°C, razem −55°C jak bez moda.
  W karcie statystyki widać obie linijki.
- **Gen naturalny nie kosztuje swojego gatunku metabolizmu,** więc zwierzęta nie jedzą więcej.
- **Nadpisanie genu naturalnego zabiera to, co dawał.** Muffalo z wszczepionym cold weakness traci swoją
  tolerancję zimna.
- **Każdy gen naturalny da się wszczepić dowolnemu zwierzęciu.** U obcego gatunku działa normalnie, bez
  korekty: muffalo z hibernacją niedźwiedzia naprawdę ją dostaje.
- **Krzyżówki międzygatunkowe** mogą odziedziczyć gen naturalny drugiego rodzica i u nich on działa.
- **Zwierzęta ze starych zapisów** dostają geny, gdy znajdą się na mapie.

### Reguły ogólne

Wynikają z cech gatunku, więc obejmują też zwierzęta z modów.

| Gen | Kto go dostaje |
|---|---|
| cold tolerant / cold super-tolerant | komfort od −35°C / od −50°C |
| heat tolerant / heat super-tolerant | komfort do 50°C / do 60°C |
| fast runner / very fast runner | prędkość od 5,5 / od 6,5 |
| tox resistance / tox immunity | odporność na toksyny od 75% / 100% |
| partial / total antitoxic lungs | odporność na skażone środowisko od 50% / 100% |
| pollution stimulus | pełna odporność na skażone środowisko |
| strong stomach | wszystko, co je padlinę |
| webbed phalanges | zwierzęta pływające |
| vacuum resistant | odporność na próżnię od 45% |
| jajorodność (VRE Saurid albo Alpha Genes) | wszystko, co składa jaja |
| pack mule (Alpha Genes) | zwierzęta juczne |
| frostbite resistance (Alpha Genes) | komfort od −50°C |
| geny mięsa, skóry i krwi | zwierzęta, które już dają dokładnie ten produkt |

### Reguły dla konkretnych gatunków

| Gen | Gatunki |
|---|---|
| dark vision | kot, puma, pantera, ryś, lisy, wilki, warg, szop, szczur i inni nocni łowcy |
| reduced pain | warg, rosomak, borsuk |
| strong immunity | szczur, szop, waste rat, sęp, wrona, megavole |
| fast wound healing | iguana, waran |
| feline claws, pride hunter (Lions and Tigers) | kot, puma, pantera, ryś, kot szablozębny, tygrys |
| clean (Alpha Genes) | kot |
| hibernation (Goji) | grizzly, niedźwiedź polarny |
| cheek pouch (Goji) | szynszyla, świnka morska, wiewiórka, piesek preriowy |

### Insektoidy

Insektoidy, razem z hybrydami owadzimi z VGE, mają własny zestaw. Z VRE Insector dostają jego geny owadzie:

| Gen | Kto |
|---|---|
| infrared sensors | wszystkie |
| cuticle shell | prawie wszystkie |
| insect flesh, insect blood, chitin leather | te, które dają takie mięso, krew i skórę |
| robust midgut | wszystkożerne |
| detoxifier tubules | odporne na toksyny |
| sealed exoskeleton | odporne na próżnię |
| hardened chitin | opancerzone |
| pyro-resistant chitin | niepalne |
| antimicrobial peptides | regenerujące się |
| acid glands | acidspitter |

Bez tych modów insektoidy dostają najbliższe geny vanilli: Robust, Dark vision, Fire resistant i geny
odporności na toksyny.

### Geny celowo pominięte

Pasują tematycznie, ale zmieniałyby zachowanie zwierząt, a nie tylko liczby:

- Cold-blooded (VRE Saurid): własny, dużo ostrzejszy kod wychłodzenia.
- Hypothermic slowdown (VRE Insector): podwoiłby wychładzanie insektoidów.
- Insect pheromones: dzikie owady przestałyby atakować oswojone.
- Cud chew (Goji): zmienia ilość jedzenia całych stad.
- Parroting (Goji): odpowiadałby na oswajanie i tresurę.
- Jelly sacks, chemfuel sacks, acid sacks, colossal, microsized: produkcja, eksplozje albo zmiana głodu.
- Unstoppable: jego mnożnika ×0 nie da się skorygować.

---

## 6. Umaszczenia

Zwierzęta mają gen umaszczenia, czyli zwykły gen koloru włosów, i młode go dziedziczą. Zwierzę może nosić kilka
takich genów, ale aktywny jest jeden, jak u ludzi.

- **Koń (7 maści) i świnka morska (6):** vanilla rysuje je w kilku wyglądach i losuje wygląd po numerze
  zwierzęcia. Z modem każdy wygląd ma swój gen i wybiera go aktywny gen. Nic nie jest przemalowywane,
  a zwierzęta z zapisu zachowują wygląd.
- **Muffalo (3 odcienie):** slate-blue to oryginalna tekstura, storm-blue jest ciemniejszy, mist-blue
  jaśniejszy. Nowe muffalo losują je mniej więcej 50/25/25.
- **Kolor z ksenogermu** nadpisuje naturalne umaszczenie i przemalowuje zwierzę jak dotąd.

Mod dodaje 7 genów koloru, których brakowało: steel-gray, cream, dun, tawny, slate-blue, storm-blue
i mist-blue. To zwykłe geny koloru włosów, więc działają też u ludzi, ale ludzie się z nimi nie rodzą.

![Naturalne umaszczenia muffalo, koni i świnek morskich](docs/screenshots/coats.jpg)

---

## 7. Ustawienia moda

| Ustawienie | Co robi | Domyślnie |
|---|---|---|
| Show a paw on animal-compatible genes | łapka na zgodnych genach | włączone |
| Repaint animal coats | przemalowanie sierści; wyłączone daje tylko przyciemnianie tekstury | włączone |
| Animals are born with their species' natural genes | nadawanie genów naturalnych i umaszczeń; wyłączenie nie zabiera genów zwierzętom, które już je mają | włączone |
| Sprite size of animals with size genes | jak mocno geny rozmiaru zmieniają zwierzę na ekranie | 0,7 |
| Psyfocus: asleep / awake | tempo odnawiania psyfocusu zwierząt (tylko z Vanilla Psycasts Expanded) | 60% / 15% |

---

## 8. Narzędzia dla ciekawych

W trybie deweloperskim: Debug actions → Outputs → Animal Xenogerms.

- **AnimalGeneCompatibility:** każdy załadowany gen z werdyktem i powodem.
- **NaturalGenesBySpecies:** każdy gatunek z jego genami naturalnymi i regułą, z której pochodzą.
- **Performance:** wypisuje do logu, ile mod kosztował w tej sesji: czas startu, liczbę zwierząt z genami na mapach
  oraz liczbę i czas wygenerowanych przemalowanych sierści.

Parametry uruchomienia gry:

- `-axgnaturalgenes` wypisuje do logu geny naturalne wszystkich gatunków.
- `-quicktest -axg_selftest` uruchamia autotest moda: tworzy kolonię, sprawdza geny naturalne, korektę bazy,
  umaszczenia, dziedziczenie, jaja, mioty i geny tresury, po czym zamyka grę. Wyniki są w logu z przedrostkiem
  `[AXG selftest]`.

Reguły i wartości są w plikach XML w folderze `Defs`, więc da się je zmieniać bez kompilacji:

| Plik | Co zawiera |
|---|---|
| `NaturalGenes.xml` | który gatunek dostaje które geny naturalne |
| `AnimalMindGenes.xml` | efekty genów uczenia i charakteru |
| `CoatPalettes.xml`, `CoatGenes.xml` | umaszczenia gatunków i nowe geny koloru |
| `AnimalGeneRules.xml` | listy używane przy ocenie zgodności genów |

---

## 9. Wydajność

Pomiar z 24.11.2026 (RimWorld 1.7.5014, wszystkie DLC, procesor i9-13900K): ten sam zapis gry ze stadem 660 zwierząt
wczytany bez moda i z modem, po trzy przebiegi.

| | bez moda | z modem |
|---|---|---|
| Jeden tick, 660 zwierząt | 0,61 ms | 0,67 ms |
| Jeden tick, 150 zwierząt | 0,19 ms | 0,20 ms (różnica w granicach rozrzutu) |
| Jeden tick, bez zwierząt | 0,07 ms | 0,07 ms |
| Pamięć na zwierzę | 8,5 KB | 9,3 KB |
| Start gry | | +175 ms |

- Koszt to około 0,09 µs na zwierzę na tick. Bez zwierząt mod nie kosztuje nic.
- Na trzeciej prędkości gra potrzebuje ticku krótszego niż 2,8 ms. 660 zwierząt zabiera z tego około 2%, a kolonia ze
  100 zwierzętami około 0,3%.
- Z dużymi modami genowymi (Vanilla Expanded Framework, Big and Small, Alpha Genes, VRE Saurid) zwierzęta mają więcej
  genów naturalnych, a różnica w ticku nadal mieści się w szumie pomiaru.
- Przemalowana sierść jest generowana przy pierwszym pojawieniu się gatunku w danym odcieniu. Tego kroku nie dało się
  zmierzyć poza prawdziwą kartą graficzną; liczby z własnej gry pokazuje wyjście **Performance** z sekcji 8.

Sprawdzenie Dubs Performance Analyzerem z 26.11.2026 (normalna gra na karcie graficznej RTX 3090, zapis z 660
zwierzętami na trzeciej prędkości, bez moda i z modem):

| Widok Analyzera | bez moda | z modem |
|---|---|---|
| Tick gry (Tick → Single Tick) | 0,75 ms | 0,80 ms |
| Prędkość | 360 z 360 TPS, 60 FPS | 360 z 360 TPS, 60 FPS |
| Harmony Patches (wszystkie 11 patchy moda) | | 0,18 ms na klatkę (1,1% klatki), 0,01-0,05 µs na wywołanie |

Pomiar można powtórzyć skryptem `tools/bench/run.sh` z repozytorium (opis w README, sekcja Performance; zrzuty z
Analyzera: `BENCH_DUBS=1 BENCH_REAL_DISPLAY=:1`).

---

## 10. Ograniczenia i plany

**Znane ograniczenia**

- Palety umaszczeń mają tylko koń, świnka morska i muffalo.
- Reguły dla konkretnych gatunków (dark vision, geny kocie, hibernacja…) wymieniają tylko zwierzęta z gry.
  Zwierzęta z modów dostają geny z reguł ogólnych.
- Mioty mnożone genem nie mają górnego limitu.
- Zapis i wczytanie gry z jajem ssaka leżącym na mapie nie były sprawdzone w grze.
- Simple mind z Big and Small jest wyłączony dla zwierząt, bo jego kod zakłada, że pawn ma umiejętności.
- Hediffy, które Vanilla Expanded Framework dodaje razem z genem, nie są oceniane przy sprawdzaniu zgodności.

**Planowane**

- Geny płodności u zwierząt.
- Ekstraktor genów przyjmujący zwierzęta.
- Umaszczenia i geny gatunkowe dla zwierząt z modów.
