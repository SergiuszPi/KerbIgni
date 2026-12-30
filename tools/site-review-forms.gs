// Формы отзывов для страницы мода, как у Kerb Navigator (2026-12-30, просьба автора): по одной на язык, название и поля
// на языке посетителя, поля Language нет. До этого страница открывала форму мода: она служебная, на английском, и в поле
// языка посетитель видел «web-ru».
//
// Вставить в тот же проект script.google.com, где report-mail.gs, report-form.gs и review-form.gs (отсюда берётся
// feedbackTable_), выбрать createSiteReviewForms, «Выполнить». Не «Начать развертывание».
// Ответы идут в таблицу отзывов, каждая форма своей вкладкой: триггер guardRow стоит на всю таблицу, поэтому защита от
// формул, письма и их лимиты действуют и на них, запускать setupReportMail заново не нужно.
// Повторный запуск новых форм не создаёт, а печатает ссылки прежних: весь журнал отдать помощнику.

// [код страницы, название, пояснение, оценка, отзыв, версия мода]
var SITE_REVIEWS = [
  ['en', 'Rate Kerb.Igni', 'Thank you for rating the mod! Answers are anonymous.', 'Rating', 'Review', 'Mod version'],
  ['ru', 'Оценка Kerb.Igni', 'Спасибо за оценку! Ответы анонимные.', 'Оценка', 'Отзыв', 'Версия мода'],
  ['pl', 'Ocena Kerb.Igni', 'Dziękujemy za ocenę! Odpowiedzi są anonimowe.', 'Ocena', 'Opinia', 'Wersja moda'],
  ['de', 'Kerb.Igni bewerten', 'Danke für deine Bewertung! Die Antworten sind anonym.', 'Bewertung', 'Rückmeldung', 'Mod-Version'],
  ['fr', 'Noter Kerb.Igni', 'Merci pour votre note ! Les réponses sont anonymes.', 'Note', 'Avis', 'Version du mod'],
  ['es', 'Valorar Kerb.Igni', '¡Gracias por tu valoración! Las respuestas son anónimas.', 'Valoración', 'Opinión', 'Versión del mod'],
  ['it', 'Valuta Kerb.Igni', 'Grazie per la valutazione! Le risposte sono anonime.', 'Valutazione', 'Recensione', 'Versione della mod'],
  ['pt', 'Avaliar Kerb.Igni', 'Obrigado pela avaliação! As respostas são anônimas.', 'Avaliação', 'Comentário', 'Versão do mod'],
  ['ja', 'Kerb.Igni の評価', '評価ありがとうございます！回答は匿名です。', '評価', '感想', 'MOD のバージョン'],
  ['zh', '评价 Kerb.Igni', '感谢您的评价！回答是匿名的。', '评分', '评语', '模组版本']
];

function createSiteReviewForms() {
  var table = feedbackTable_('reviewTable', 'Kerb.Igni: отзывы');
  var links = SITE_REVIEWS.map(function (row) {
    return row[0] + ' ' + siteReviewForm_(row, table);
  });
  // Одним куском: его целиком переносят в сборщик страницы.
  Logger.log(links.join('\n'));
}

function siteReviewForm_(row, table) {
  var properties = PropertiesService.getScriptProperties();
  var key = 'siteReview_' + row[0];
  var id = properties.getProperty(key);
  var form = id ? FormApp.openById(id) : FormApp.create(row[1]);
  if (!id) {
    form.setTitle(row[1]).setDescription(row[2]);
    form.setCollectEmail(false);
    try { form.setRequireLogin(false); } catch (e) {} // есть только у организаций
    try { form.setPublished(true); } catch (e) {} // новые формы ещё надо опубликовать
    // Звёзды, как у Навигатора: пять звёзд - вид оценки по умолчанию. 2026-12-30: setBounds у неё нет, первый запуск на
    // нём и упал.
    var score = form.addRatingItem();
    score.setTitle(row[3]).setRequired(true);
    form.addParagraphTextItem().setTitle(row[4]);
    form.addTextItem().setTitle(row[5]);
    properties.setProperty(key, form.getId());
  }

  var linked = null;
  try { linked = form.getDestinationId(); } catch (e) {} // у формы без таблицы бросает
  if (linked !== table.getId()) {
    form.setDestination(FormApp.DestinationType.SPREADSHEET, table.getId());
  }

  // Ссылка с заполненной версией: из неё берутся адрес формы и номер поля.
  var version = form.getItems(FormApp.ItemType.TEXT)[0].asTextItem();
  return form.createResponse().withItemResponse(version.createResponse('VERSION')).toPrefilledUrl();
}
