// Создаёт Google Форму отзывов (plugin/src/KerbIgni.Plugin/FeedbackPage.cs). Нужны функции из report-form.gs,
// как запустить - в начале report-mail.gs. Форма одна на все языки: игрок её не видит, мод шлёт ответ сам, а язык
// игры приходит своим полем.

function createReviewForm() {
  createForm_('reviewForm', 'Kerb.Igni: reviews', 'reviewTable', 'Kerb.Igni: отзывы', [
    ['Score', 'score'], ['Review', 'paragraph'], ['Version', 'text'], ['Language', 'text']
  ]);
}
