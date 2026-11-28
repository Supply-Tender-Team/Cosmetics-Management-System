const team = document.querySelector('.wand-team');
const initials = [...team.querySelectorAll('.wand-team__initials button')];
const cards = [...team.querySelectorAll('.wand-team__card')];

const stage = team.querySelector(".wand-team__cards");
const burst = team.querySelector(".wand-team__burst");
const powder = team.querySelector(".wand-team__powder");
const reducedMotion = matchMedia("(prefers-reduced-motion: reduce)");

initials.forEach(button => {
    button.addEventListener('click', () => {
        if (button.getAttribute('aria-expanded') === 'true') return;
        const origin = button.getBoundingClientRect();
        const destination = stage.getBoundingClientRect();
        stage.style.setProperty("--throw-x", (origin.left + origin.width / 2 - destination.left - destination.width / 2) + "px");
        stage.style.setProperty("--throw-y", (origin.top + origin.height / 2 - destination.top) + "px");
        burst.classList.remove("is-flaring");
        if (!reducedMotion.matches) {
            void burst.offsetWidth;
            burst.classList.add("is-flaring");
            const particles = Array.from({ length: 64 }, (_, index) => {
                const speck = document.createElement('i');
                const angle = index * 2.4;
                const distance = 2 + (index % 11) * .62;
                const progress = (index % 16 + .5) / 16;
                const side = Math.floor(index / 16);
                const x = side === 0 || side === 2 ? progress : side === 1 ? 1 : 0;
                const y = side === 1 || side === 3 ? progress : side === 2 ? 1 : 0;
                speck.style.left = (x * 100) + '%';
                speck.style.top = (y * 100) + '%';
                speck.style.setProperty('--scatter-x', Math.cos(angle) * distance);
                speck.style.setProperty('--scatter-y', Math.sin(angle) * distance);
                speck.style.setProperty('--grain', (2 + index % 5) + 'px');
                speck.style.setProperty('--delay', (index % 7) * 18 + 'ms');
                return speck;
            });
            powder.replaceChildren(...particles);
        }
        stage.dataset.shade = String(initials.indexOf(button) % 3);
        initials.forEach(initial => initial.setAttribute('aria-expanded', String(initial === button)));
        cards.forEach(card => { card.hidden = card.id !== button.getAttribute('aria-controls'); });
    });
});

const mentors = team.querySelector('.wand-mentors');
const mentorsToggle = document.getElementById('mentorsToggle');
const mentorsPeople = document.getElementById('mentorsPeople');
const motionToggle = mentors.querySelector('.wand-mentors__motion');

mentorsToggle.addEventListener('click', () => {
    mentorsPeople.showModal();
    mentorsToggle.setAttribute('aria-expanded', 'true');
});
mentorsPeople.addEventListener('close', () => {
    mentorsToggle.setAttribute('aria-expanded', 'false');
    mentorsToggle.focus();
});
mentorsPeople.addEventListener('click', event => {
    if (event.target !== mentorsPeople) return;
    const bounds = mentorsPeople.getBoundingClientRect();
    if (event.clientX < bounds.left || event.clientX > bounds.right ||
        event.clientY < bounds.top || event.clientY > bounds.bottom) mentorsPeople.close();
});

function syncMentorMotion() {
    motionToggle.hidden = reducedMotion.matches;
}

motionToggle.addEventListener('click', () => {
    const paused = mentors.classList.toggle('is-motion-paused');
    motionToggle.setAttribute('aria-pressed', String(paused));
    motionToggle.textContent = paused ? 'Resume card motion' : 'Pause card motion';
});
reducedMotion.addEventListener('change', syncMentorMotion);
syncMentorMotion();
