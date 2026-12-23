# Игни: диалоги (русский текст утверждён 2026-12-23)

Этап 10. Есть русский текст, выбранная русская озвучка (`out/voice/ru_itog`) и перевод на остальные
9 языков (в конце файла). Английская и польская озвучка
выбраны (`out/voice/en_itog`, `pl_itog`). На остальных языках звучит английская,
текст на экране - на всех 10 языках. В моде: тексты в `mod/KerbIgni/Localization/IgniVoice.cfg`,
записи в `mod/KerbIgni/PluginData/voice`, код - `StoryVoice`.

**К** - кербонавт, **Ц** - центр управления. Первые реплики К в событиях 1 и 2 - слова автора. Порядок «сначала
древняя хрень, потом корабль» - решение автора 2026-12-23.

Правила, по которым написано:

- каждый диалог играет один раз за сохранение;
- реплика короткая, чтобы её было слышно сквозь помехи и чтобы текст успевали прочитать;
- у К нет слов «я сделал» и «я сделала»: лететь может и кербонавт, и кербонавтка;
- имён нет: в корабле может сидеть кто угодно;
- до конца изучения (событие 5) никто не говорит, что на чертежах и откуда корабль;
- если в аппарате никого нет, говорит только Ц: запасной вариант под каждым диалогом.

## 1. На сканере что-то есть

Когда: передан обзор Игни с орбиты, на карте появилась метка.

- **К:** Хьюстон, на сканере что-то непонятное.
- **Ц:** Протрите сканер.
- **К:** Протёрли. Непонятное стало чётче. И оно из металла.
- **Ц:** Отмечаем на карте. Кому-то придётся слетать.

Без экипажа:

- **Ц:** Внимание, на сканере что-то непонятное. Протереть сканер некому.
- **Ц:** Отмечаем на карте. Кому-то придётся слетать.

## 2. Древняя хрень

Когда: до звездолёта меньше 5 км, он появился.

- **К:** Хьюстон, здесь какая-то древняя хрень.
- **Ц:** Доложите по протоколу.
- **К:** Древняя хрень. И она огромная.
- **Ц:** Садитесь рядом. Рядом, а не сверху.

Без экипажа:

- **Ц:** На камере что-то огромное. И очень древнее.
- **Ц:** Что это, непонятно. Нужен кто-то с руками.

## 3. Корабль

Когда: кербонавт вошёл в хранилище и взял данные. Экипаж здесь есть всегда.

- **К:** Хьюстон, это корабль.
- **Ц:** Наш?
- **К:** Не наш. От наших столько не остаётся. Здесь чертежи, они уже в рюкзаке.
- **Ц:** Несите в кабину и передавайте. Рюкзак не трясти.

## 4. Данные у учёных

Когда: данные переданы по связи или привезены на Кербин.

- **Ц:** Данные у нас. Учёные заперлись в лаборатории.
- **К:** А если они там что-нибудь взорвут?
- **Ц:** Тогда мы услышим. А пока просят не стучать.

Без экипажа:

- **Ц:** Данные у нас. Учёные заперлись в лаборатории и просят не стучать.
- **Ц:** Если что-нибудь взорвут, мы услышим.

## 5. Изучение закончено

Когда: прошёл срок изучения. Игрок в это время может быть где угодно.

- **Ц:** Внимание всем. Учёные вышли из лаборатории.
- **К:** И что это было?
- **Ц:** Звездолёт. Строили его не мы. В чертежах бочка, а в бочке маленькое солнце.
- **К:** Они же не будут это строить?
- **Ц:** Уже ищут бочку.

Без экипажа:

- **Ц:** Внимание всем. Учёные вышли из лаборатории. Это звездолёт, и строили его не мы.
- **Ц:** В чертежах бочка, а в бочке маленькое солнце. Учёные уже ищут бочку.

# Переводы: английский и польский (утверждены автором 2026-12-23)

Номер - событие и реплика, `u` - без экипажа, К - кербонавт, Ц - центр управления; те же номера у файлов озвучки.
Слова взяты из текстов мода: starship и statek gwiezdny, blueprints и plany, barrel with a little sun и beczka.
Кербонавт и здесь не выдаёт, он это или она: вместо «przetarliśmy» стоит «przetarty».

| Номер | Русский | English | Polski |
|---|---|---|---|
| 1.1 К | Хьюстон, на сканере что-то непонятное. | Houston, the scanner is picking up something strange. | Houston, na skanerze jest coś dziwnego. |
| 1.2 Ц | Протрите сканер. | Wipe the scanner. | Przetrzyjcie skaner. |
| 1.3 К | Протёрли. Непонятное стало чётче. И оно из металла. | Wiped. The strange thing just got sharper. And it's made of metal. | Przetarty. To coś widać teraz wyraźniej. I jest z metalu. |
| 1.4 Ц | Отмечаем на карте. Кому-то придётся слетать. | Marking it on the map. Someone will have to go there. | Zaznaczamy na mapie. Ktoś będzie musiał tam polecieć. |
| 1u.1 Ц | Внимание, на сканере что-то непонятное. Протереть сканер некому. | Attention, the scanner is picking up something strange. There's no one up there to wipe it. | Uwaga, na skanerze jest coś dziwnego. Nie ma kto go przetrzeć. |
| 1u.2 Ц | Отмечаем на карте. Кому-то придётся слетать. | Marking it on the map. Someone will have to go there. | Zaznaczamy na mapie. Ktoś będzie musiał tam polecieć. |
| 2.1 К | Хьюстон, здесь какая-то древняя хрень. | Houston, there's some kind of ancient crap down here. | Houston, tu jest jakieś pradawne cholerstwo. |
| 2.2 Ц | Доложите по протоколу. | Report by the book, please. | Proszę meldować zgodnie z protokołem. |
| 2.3 К | Древняя хрень. И она огромная. | Ancient crap. And it's huge. | Pradawne cholerstwo. I jest ogromne. |
| 2.4 Ц | Садитесь рядом. Рядом, а не сверху. | Land next to it. Next to it, not on top of it. | Lądujcie obok. Obok, a nie na nim. |
| 2u.1 Ц | На камере что-то огромное. И очень древнее. | There's something huge on the camera. And very old. | Na kamerze jest coś ogromnego. I bardzo starego. |
| 2u.2 Ц | Что это, непонятно. Нужен кто-то с руками. | No idea what it is. We need someone with hands. | Nie wiadomo, co to jest. Potrzebny ktoś z rękami. |
| 3.1 К | Хьюстон, это корабль. | Houston, it's a ship. | Houston, to statek. |
| 3.2 Ц | Наш? | One of ours? | Nasz? |
| 3.3 К | Не наш. От наших столько не остаётся. Здесь чертежи, они уже в рюкзаке. | Not ours. Ours never leave this much behind. There are blueprints here, they're already in the backpack. | Nie nasz. Po naszych tyle nie zostaje. Są tu plany, już w plecaku. |
| 3.4 Ц | Несите в кабину и передавайте. Рюкзак не трясти. | Take them to the cabin and transmit. Don't shake the backpack. | Zanieście je do kabiny i prześlijcie. Plecakiem nie trząść. |
| 4.1 Ц | Данные у нас. Учёные заперлись в лаборатории. | We have the data. The scientists have locked themselves in the laboratory. | Mamy dane. Naukowcy zamknęli się w laboratorium. |
| 4.2 К | А если они там что-нибудь взорвут? | What if they blow something up in there? | A jeśli coś tam wysadzą? |
| 4.3 Ц | Тогда мы услышим. А пока просят не стучать. | Then we'll hear it. Until then, they ask us not to knock. | To usłyszymy. A na razie proszą, żeby nie pukać. |
| 4u.1 Ц | Данные у нас. Учёные заперлись в лаборатории и просят не стучать. | We have the data. The scientists have locked themselves in the laboratory and ask us not to knock. | Mamy dane. Naukowcy zamknęli się w laboratorium i proszą, żeby nie pukać. |
| 4u.2 Ц | Если что-нибудь взорвут, мы услышим. | If they blow something up, we'll hear it. | Jeśli coś wysadzą, usłyszymy. |
| 5.1 Ц | Внимание всем. Учёные вышли из лаборатории. | Attention, everyone. The scientists have come out of the laboratory. | Uwaga, wszyscy. Naukowcy wyszli z laboratorium. |
| 5.2 К | И что это было? | So what was it? | I co to było? |
| 5.3 Ц | Звездолёт. Строили его не мы. В чертежах бочка, а в бочке маленькое солнце. | A starship. We didn't build it. The blueprints show a barrel, and in the barrel there's a little sun. | Statek gwiezdny. Nie my go zbudowaliśmy. Na planach jest beczka, a w beczce małe słońce. |
| 5.4 К | Они же не будут это строить? | They're not going to build that, are they? | Chyba nie będą tego budować? |
| 5.5 Ц | Уже ищут бочку. | They're already looking for a barrel. | Już szukają beczki. |
| 5u.1 Ц | Внимание всем. Учёные вышли из лаборатории. Это звездолёт, и строили его не мы. | Attention, everyone. The scientists have come out of the laboratory. It's a starship, and we didn't build it. | Uwaga, wszyscy. Naukowcy wyszli z laboratorium. To statek gwiezdny i nie my go zbudowaliśmy. |
| 5u.2 Ц | В чертежах бочка, а в бочке маленькое солнце. Учёные уже ищут бочку. | The blueprints show a barrel, and in the barrel there's a little sun. The scientists are already looking for a barrel. | Na planach jest beczka, a w beczce małe słońce. Naukowcy już szukają beczki. |

# Переводы: остальные 7 языков (2026-12-23, только текст на экране)

Номера те же, что в таблице выше. Голос на этих языках английский. Слова взяты из текстов мода.

## Немецкий (`de`)

| Номер | Текст |
|---|---|
| 1.1 К | Houston, auf dem Scanner ist etwas Seltsames. |
| 1.2 Ц | Wischt den Scanner ab. |
| 1.3 К | Abgewischt. Das Seltsame ist jetzt schärfer. Und es ist aus Metall. |
| 1.4 Ц | Wir markieren es auf der Karte. Jemand wird hinfliegen müssen. |
| 1u.1 Ц | Achtung, auf dem Scanner ist etwas Seltsames. Zum Abwischen ist niemand da. |
| 1u.2 Ц | Wir markieren es auf der Karte. Jemand wird hinfliegen müssen. |
| 2.1 К | Houston, hier liegt irgendein uralter Krempel. |
| 2.2 Ц | Bitte Meldung nach Vorschrift. |
| 2.3 К | Uralter Krempel. Und zwar ein riesiger. |
| 2.4 Ц | Landet daneben. Daneben, nicht obendrauf. |
| 2u.1 Ц | Auf der Kamera ist etwas Riesiges. Und sehr Altes. |
| 2u.2 Ц | Was es ist, wissen wir nicht. Wir brauchen jemanden mit Händen. |
| 3.1 К | Houston, das ist ein Schiff. |
| 3.2 Ц | Eins von uns? |
| 3.3 К | Nein. Von unseren bleibt nie so viel übrig. Hier sind Baupläne, sie sind schon im Rucksack. |
| 3.4 Ц | Bringt sie in die Kabine und übertragt sie. Den Rucksack nicht schütteln. |
| 4.1 Ц | Wir haben die Daten. Die Wissenschaftler haben sich im Labor eingeschlossen. |
| 4.2 К | Und wenn sie da drin etwas in die Luft jagen? |
| 4.3 Ц | Dann hören wir es. Bis dahin bitten sie darum, nicht zu klopfen. |
| 4u.1 Ц | Wir haben die Daten. Die Wissenschaftler haben sich im Labor eingeschlossen und bitten darum, nicht zu klopfen. |
| 4u.2 Ц | Wenn sie etwas in die Luft jagen, hören wir es. |
| 5.1 Ц | Achtung, an alle. Die Wissenschaftler sind aus dem Labor gekommen. |
| 5.2 К | Und, was war es? |
| 5.3 Ц | Ein Raumschiff. Gebaut haben wir es nicht. Auf den Bauplänen ist ein Fass, und in dem Fass eine kleine Sonne. |
| 5.4 К | Die wollen das doch nicht etwa bauen? |
| 5.5 Ц | Sie suchen schon ein Fass. |
| 5u.1 Ц | Achtung, an alle. Die Wissenschaftler sind aus dem Labor gekommen. Es ist ein Raumschiff, und gebaut haben wir es nicht. |
| 5u.2 Ц | Auf den Bauplänen ist ein Fass, und in dem Fass eine kleine Sonne. Die Wissenschaftler suchen schon ein Fass. |

## Французский (`fr`)

| Номер | Текст |
|---|---|
| 1.1 К | Houston, il y a quelque chose de bizarre sur le scanner. |
| 1.2 Ц | Essuyez le scanner. |
| 1.3 К | C'est fait. La chose bizarre est plus nette. Et elle est en métal. |
| 1.4 Ц | On l'indique sur la carte. Quelqu'un devra aller voir. |
| 1u.1 Ц | Attention, il y a quelque chose de bizarre sur le scanner. Et personne pour l'essuyer. |
| 1u.2 Ц | On l'indique sur la carte. Quelqu'un devra aller voir. |
| 2.1 К | Houston, il y a ici une espèce de vieux machin antique. |
| 2.2 Ц | Faites votre rapport selon le protocole. |
| 2.3 К | Un vieux machin antique. Et il est énorme. |
| 2.4 Ц | Posez-vous à côté. À côté, pas dessus. |
| 2u.1 Ц | Il y a quelque chose d'énorme sur la caméra. Et de très ancien. |
| 2u.2 Ц | Impossible de dire ce que c'est. Il nous faut quelqu'un avec des mains. |
| 3.1 К | Houston, c'est un vaisseau. |
| 3.2 Ц | Un des nôtres ? |
| 3.3 К | Non. Des nôtres, il n'en reste jamais autant. Il y a des plans ici, ils sont déjà dans le sac à dos. |
| 3.4 Ц | Rapportez-les dans la cabine et transmettez. Ne secouez pas le sac à dos. |
| 4.1 Ц | On a les données. Les scientifiques se sont enfermés dans le laboratoire. |
| 4.2 К | Et s'ils font sauter quelque chose là-dedans ? |
| 4.3 Ц | Alors on l'entendra. En attendant, ils demandent qu'on ne frappe pas. |
| 4u.1 Ц | On a les données. Les scientifiques se sont enfermés dans le laboratoire et demandent qu'on ne frappe pas. |
| 4u.2 Ц | S'ils font sauter quelque chose, on l'entendra. |
| 5.1 Ц | Attention, à tous. Les scientifiques sont sortis du laboratoire. |
| 5.2 К | Alors, c'était quoi ? |
| 5.3 Ц | Un vaisseau interstellaire. Ce n'est pas nous qui l'avons construit. Sur les plans, il y a un tonneau, et dans le tonneau, un petit soleil. |
| 5.4 К | Ils ne vont quand même pas construire ça ? |
| 5.5 Ц | Ils cherchent déjà un tonneau. |
| 5u.1 Ц | Attention, à tous. Les scientifiques sont sortis du laboratoire. C'est un vaisseau interstellaire, et ce n'est pas nous qui l'avons construit. |
| 5u.2 Ц | Sur les plans, il y a un tonneau, et dans le tonneau, un petit soleil. Les scientifiques cherchent déjà un tonneau. |

## Испанский (`es-es`)

| Номер | Текст |
|---|---|
| 1.1 К | Houston, hay algo raro en el escáner. |
| 1.2 Ц | Limpiad el escáner. |
| 1.3 К | Hecho. Lo raro ahora se ve más nítido. Y es de metal. |
| 1.4 Ц | Lo marcamos en el mapa. Alguien tendrá que ir hasta allí. |
| 1u.1 Ц | Atención, hay algo raro en el escáner. Y no hay nadie para limpiarlo. |
| 1u.2 Ц | Lo marcamos en el mapa. Alguien tendrá que ir hasta allí. |
| 2.1 К | Houston, aquí hay una especie de trasto antiquísimo. |
| 2.2 Ц | Informad según el protocolo. |
| 2.3 К | Un trasto antiquísimo. Y es enorme. |
| 2.4 Ц | Aterrizad al lado. Al lado, no encima. |
| 2u.1 Ц | Hay algo enorme en la cámara. Y muy antiguo. |
| 2u.2 Ц | No se sabe qué es. Necesitamos a alguien con manos. |
| 3.1 К | Houston, es una nave. |
| 3.2 Ц | ¿De las nuestras? |
| 3.3 К | No. De las nuestras nunca queda tanto. Aquí hay planos, ya están en la mochila. |
| 3.4 Ц | Llevadlos a la cabina y transmitid. No agitéis la mochila. |
| 4.1 Ц | Tenemos los datos. Los científicos se han encerrado en el laboratorio. |
| 4.2 К | ¿Y si hacen estallar algo ahí dentro? |
| 4.3 Ц | Entonces lo oiremos. Mientras tanto, piden que nadie llame a la puerta. |
| 4u.1 Ц | Tenemos los datos. Los científicos se han encerrado en el laboratorio y piden que nadie llame a la puerta. |
| 4u.2 Ц | Si hacen estallar algo, lo oiremos. |
| 5.1 Ц | Atención a todos. Los científicos han salido del laboratorio. |
| 5.2 К | ¿Y qué era? |
| 5.3 Ц | Una nave estelar. No la construimos nosotros. En los planos hay un barril, y en el barril, un pequeño sol. |
| 5.4 К | No irán a construir eso, ¿verdad? |
| 5.5 Ц | Ya están buscando un barril. |
| 5u.1 Ц | Atención a todos. Los científicos han salido del laboratorio. Es una nave estelar, y no la construimos nosotros. |
| 5u.2 Ц | En los planos hay un barril, y en el barril, un pequeño sol. Los científicos ya están buscando un barril. |

## Итальянский (`it`)

| Номер | Текст |
|---|---|
| 1.1 К | Houston, sullo scanner c'è qualcosa di strano. |
| 1.2 Ц | Pulite lo scanner. |
| 1.3 К | Fatto. La cosa strana ora è più nitida. Ed è di metallo. |
| 1.4 Ц | La segniamo sulla mappa. Qualcuno dovrà andarci. |
| 1u.1 Ц | Attenzione, sullo scanner c'è qualcosa di strano. E non c'è nessuno che possa pulirlo. |
| 1u.2 Ц | La segniamo sulla mappa. Qualcuno dovrà andarci. |
| 2.1 К | Houston, qui c'è una specie di antichissimo aggeggio. |
| 2.2 Ц | Fate rapporto secondo il protocollo. |
| 2.3 К | Un antichissimo aggeggio. Ed è enorme. |
| 2.4 Ц | Atterrate accanto. Accanto, non sopra. |
| 2u.1 Ц | Sulla telecamera c'è qualcosa di enorme. E di molto antico. |
| 2u.2 Ц | Non si capisce che cosa sia. Ci serve qualcuno con le mani. |
| 3.1 К | Houston, è un'astronave. |
| 3.2 Ц | Una delle nostre? |
| 3.3 К | No. Delle nostre non resta mai così tanto. Qui ci sono dei progetti, sono già nello zaino. |
| 3.4 Ц | Portateli in cabina e trasmettete. Non scuotete lo zaino. |
| 4.1 Ц | Abbiamo i dati. Gli scienziati si sono chiusi in laboratorio. |
| 4.2 К | E se là dentro fanno saltare in aria qualcosa? |
| 4.3 Ц | Allora lo sentiremo. Per ora chiedono di non bussare. |
| 4u.1 Ц | Abbiamo i dati. Gli scienziati si sono chiusi in laboratorio e chiedono di non bussare. |
| 4u.2 Ц | Se fanno saltare in aria qualcosa, lo sentiremo. |
| 5.1 Ц | Attenzione a tutti. Gli scienziati sono usciti dal laboratorio. |
| 5.2 К | Allora, che cos'era? |
| 5.3 Ц | Un'astronave interstellare. Non l'abbiamo costruita noi. Nei progetti c'è un barile, e nel barile un piccolo sole. |
| 5.4 К | Non vorranno mica costruirlo? |
| 5.5 Ц | Stanno già cercando un barile. |
| 5u.1 Ц | Attenzione a tutti. Gli scienziati sono usciti dal laboratorio. È un'astronave interstellare, e non l'abbiamo costruita noi. |
| 5u.2 Ц | Nei progetti c'è un barile, e nel barile un piccolo sole. Gli scienziati stanno già cercando un barile. |

## Португальский (Бразилия) (`pt-br`)

| Номер | Текст |
|---|---|
| 1.1 К | Houston, tem algo estranho no scanner. |
| 1.2 Ц | Limpem o scanner. |
| 1.3 К | Pronto. A coisa estranha ficou mais nítida. E é de metal. |
| 1.4 Ц | Vamos marcar no mapa. Alguém vai ter que ir até lá. |
| 1u.1 Ц | Atenção, tem algo estranho no scanner. E não há ninguém para limpá-lo. |
| 1u.2 Ц | Vamos marcar no mapa. Alguém vai ter que ir até lá. |
| 2.1 К | Houston, tem uma tralha antiquíssima aqui. |
| 2.2 Ц | Informem conforme o protocolo. |
| 2.3 К | Uma tralha antiquíssima. E é enorme. |
| 2.4 Ц | Pousem ao lado. Ao lado, não em cima. |
| 2u.1 Ц | Tem algo enorme na câmera. E muito antigo. |
| 2u.2 Ц | Não dá para saber o que é. Precisamos de alguém com mãos. |
| 3.1 К | Houston, é uma nave. |
| 3.2 Ц | Uma das nossas? |
| 3.3 К | Não. Das nossas nunca sobra tanto. Tem projetos aqui, já estão na mochila. |
| 3.4 Ц | Levem para a cabine e transmitam. Não sacudam a mochila. |
| 4.1 Ц | Estamos com os dados. Os cientistas se trancaram no laboratório. |
| 4.2 К | E se eles explodirem alguma coisa lá dentro? |
| 4.3 Ц | Aí a gente vai ouvir. Por enquanto, pedem que ninguém bata à porta. |
| 4u.1 Ц | Estamos com os dados. Os cientistas se trancaram no laboratório e pedem que ninguém bata à porta. |
| 4u.2 Ц | Se explodirem alguma coisa, a gente vai ouvir. |
| 5.1 Ц | Atenção, todos. Os cientistas saíram do laboratório. |
| 5.2 К | E o que era aquilo? |
| 5.3 Ц | Uma nave estelar. Não fomos nós que construímos. Nos projetos há um barril, e no barril, um pequeno sol. |
| 5.4 К | Eles não vão construir isso, vão? |
| 5.5 Ц | Já estão procurando um barril. |
| 5u.1 Ц | Atenção, todos. Os cientistas saíram do laboratório. É uma nave estelar, e não fomos nós que construímos. |
| 5u.2 Ц | Nos projetos há um barril, e no barril, um pequeno sol. Os cientistas já estão procurando um barril. |

## Японский (`ja`)

| Номер | Текст |
|---|---|
| 1.1 К | ヒューストン、スキャナーに何か変なものが映っている。 |
| 1.2 Ц | スキャナーを拭いてください。 |
| 1.3 К | 拭いた。変なものがもっとはっきり見える。しかも金属製だ。 |
| 1.4 Ц | 地図に記します。誰かが行くしかありませんね。 |
| 1u.1 Ц | 注意、スキャナーに何か変なものが映っています。拭く人がいません。 |
| 1u.2 Ц | 地図に記します。誰かが行くしかありませんね。 |
| 2.1 К | ヒューストン、ここに何か大昔のガラクタがある。 |
| 2.2 Ц | 規定どおりに報告してください。 |
| 2.3 К | 大昔のガラクタだ。しかも巨大だ。 |
| 2.4 Ц | 隣に着陸してください。隣です、上ではなく。 |
| 2u.1 Ц | カメラに何か巨大なものが映っています。しかも、とても古いものです。 |
| 2u.2 Ц | 正体は不明です。手のある誰かが必要です。 |
| 3.1 К | ヒューストン、これは船だ。 |
| 3.2 Ц | うちの船ですか？ |
| 3.3 К | 違う。うちの船なら、こんなに残らない。設計図がある。もうリュックに入れた。 |
| 3.4 Ц | 船室に運んで送信してください。リュックは振らないこと。 |
| 4.1 Ц | データを受け取りました。科学者たちは研究室に閉じこもりました。 |
| 4.2 К | 中で何か爆発させたら？ |
| 4.3 Ц | その時は聞こえます。それまではノックしないでほしいそうです。 |
| 4u.1 Ц | データを受け取りました。科学者たちは研究室に閉じこもり、ノックしないでほしいと言っています。 |
| 4u.2 Ц | 何か爆発させたら、聞こえるはずです。 |
| 5.1 Ц | 全員に連絡します。科学者たちが研究室から出てきました。 |
| 5.2 К | それで、何だったんだ？ |
| 5.3 Ц | 宇宙船です。造ったのは我々ではありません。設計図には樽が描かれていて、樽の中に小さな太陽があります。 |
| 5.4 К | まさか、あれを造る気じゃないだろうな？ |
| 5.5 Ц | もう樽を探しています。 |
| 5u.1 Ц | 全員に連絡します。科学者たちが研究室から出てきました。あれは宇宙船で、造ったのは我々ではありません。 |
| 5u.2 Ц | 設計図には樽が描かれていて、樽の中に小さな太陽があります。科学者たちはもう樽を探しています。 |

## Китайский (`zh-cn`)

| Номер | Текст |
|---|---|
| 1.1 К | 休斯顿，扫描仪上有个奇怪的东西。 |
| 1.2 Ц | 擦一擦扫描仪。 |
| 1.3 К | 擦过了。奇怪的东西更清楚了，而且是金属的。 |
| 1.4 Ц | 已标在地图上。得有人飞过去看看。 |
| 1u.1 Ц | 注意，扫描仪上有个奇怪的东西。那边没有人能擦扫描仪。 |
| 1u.2 Ц | 已标在地图上。得有人飞过去看看。 |
| 2.1 К | 休斯顿，这里有个不知哪个年代的老古董。 |
| 2.2 Ц | 请按规程报告。 |
| 2.3 К | 一个老古董。而且大得要命。 |
| 2.4 Ц | 降落在旁边。是旁边，不是上面。 |
| 2u.1 Ц | 摄像头里有个巨大的东西，而且非常古老。 |
| 2u.2 Ц | 看不出是什么。需要一个有手的人。 |
| 3.1 К | 休斯顿，这是一艘飞船。 |
| 3.2 Ц | 是我们的吗？ |
| 3.3 К | 不是。我们的飞船从来剩不下这么多。这里有蓝图，已经装进背包了。 |
| 3.4 Ц | 带回座舱，把数据传回来。别晃背包。 |
| 4.1 Ц | 数据收到了。科学家们把自己锁在了实验室里。 |
| 4.2 К | 万一他们在里面炸了什么呢？ |
| 4.3 Ц | 那我们会听见的。在那之前，他们请大家不要敲门。 |
| 4u.1 Ц | 数据收到了。科学家们把自己锁在了实验室里，请大家不要敲门。 |
| 4u.2 Ц | 要是炸了什么，我们会听见的。 |
| 5.1 Ц | 全体注意。科学家们从实验室出来了。 |
| 5.2 К | 那到底是什么？ |
| 5.3 Ц | 一艘星际飞船。不是我们造的。蓝图上画着一个桶，桶里有个小太阳。 |
| 5.4 К | 他们该不会要造这个吧？ |
| 5.5 Ц | 他们已经在找桶了。 |
| 5u.1 Ц | 全体注意。科学家们从实验室出来了。那是一艘星际飞船，而且不是我们造的。 |
| 5u.2 Ц | 蓝图上画着一个桶，桶里有个小太阳。科学家们已经在找桶了。 |
