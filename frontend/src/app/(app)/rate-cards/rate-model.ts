import type { BusinessProfile, RateCard } from "@/lib/client-types";

// The checks on the rate card and business details forms, and what they send to the API.

/** A band with this many workers covers every larger factory. */
export const OPEN_ENDED = 99999;

export type BandRow = { workersUpTo: string; manDays: string };

export type RateValues = {
  schemeCode: string;
  region: string;
  dayRate: string;
  reportFee: string;
  lodgingPerNight: string;
  portalFee: string;
  validFrom: string;
  validTo: string;
  bands: BandRow[];
};

const STARTING_BANDS: BandRow[] = [
  { workersUpTo: "200", manDays: "1" },
  { workersUpTo: "500", manDays: "2" },
  { workersUpTo: "1000", manDays: "3" },
  { workersUpTo: String(OPEN_ENDED), manDays: "4" },
];

export function rateValues(card: RateCard | null): RateValues {
  return card
    ? {
        schemeCode: card.schemeCode,
        region: card.region,
        dayRate: String(card.dayRate),
        reportFee: String(card.reportFee),
        lodgingPerNight: String(card.lodgingPerNight),
        portalFee: card.portalFee ? String(card.portalFee) : "",
        validFrom: card.validFrom,
        validTo: card.validTo,
        bands: card.bands.map((band) => ({ workersUpTo: String(band.workersUpTo), manDays: String(band.manDays) })),
      }
    : { schemeCode: "", region: "India", dayRate: "", reportFee: "", lodgingPerNight: "", portalFee: "", validFrom: "", validTo: "", bands: STARTING_BANDS };
}

const amount = (text: string, least: number) => text.trim() !== "" && Number.isFinite(Number(text)) && Number(text) >= least;
const whole = (text: string, least: number, most: number) => /^\d+$/.test(text.trim()) && Number(text) >= least && Number(text) <= most;

export function checkRate(values: RateValues): Record<string, string> {
  const errors: Record<string, string> = {};
  if (!values.schemeCode) errors.schemeCode = "Choose a scheme.";
  if (!amount(values.dayRate, 1)) errors.dayRate = "Enter a rate of 1 or more.";
  if (!amount(values.reportFee, 0)) errors.reportFee = "Enter an amount of 0 or more.";
  if (!amount(values.lodgingPerNight, 0)) errors.lodgingPerNight = "Enter an amount of 0 or more.";
  if (values.portalFee.trim() && !amount(values.portalFee, 0)) errors.portalFee = "Enter an amount of 0 or more.";
  if (!values.validFrom) errors.validFrom = "Choose the first day this rate card applies.";
  if (!values.validTo) errors.validTo = "Choose the last day this rate card applies.";
  else if (values.validFrom && values.validTo < values.validFrom) errors.validTo = "The last day cannot be before the first day.";
  if (!values.bands.length) errors.bands = "Add at least one size band.";
  const seen = new Set<string>();
  values.bands.forEach((band, index) => {
    if (!whole(band.workersUpTo, 1, OPEN_ENDED)) errors[`bands.${index}.workersUpTo`] = "Enter a number of workers from 1 to 99,999.";
    else if (seen.has(band.workersUpTo.trim())) errors[`bands.${index}.workersUpTo`] = "Each size band needs a different number of workers.";
    seen.add(band.workersUpTo.trim());
    if (!whole(band.manDays, 1, 60)) errors[`bands.${index}.manDays`] = "Enter man-days from 1 to 60.";
  });
  return errors;
}

export function ratePayload(values: RateValues) {
  return {
    schemeCode: values.schemeCode,
    region: values.region,
    dayRate: Number(values.dayRate),
    reportFee: Number(values.reportFee),
    lodgingPerNight: Number(values.lodgingPerNight),
    portalFee: values.portalFee.trim() ? Number(values.portalFee) : null,
    validFrom: values.validFrom,
    validTo: values.validTo,
    bands: values.bands.map((band) => ({ workersUpTo: Number(band.workersUpTo), manDays: Number(band.manDays) })),
  };
}

/** The server names a band's field Bands[0].ManDays; the form names it bands.0.manDays. */
export function bandErrors(errors: Record<string, string[]>): Record<string, string[]> {
  return Object.fromEntries(
    Object.entries(errors).map(([field, messages]) => [
      field.replace(/^Bands\[(\d+)\]\.(\w)(\w*)$/, (_, index: string, first: string, rest: string) => `bands.${index}.${first.toLowerCase()}${rest}`).replace(/^\w/, (first) => first.toLowerCase()),
      messages,
    ]),
  );
}

export const bandLabel = (workersUpTo: number) => (workersUpTo >= OPEN_ENDED ? "Larger" : `To ${workersUpTo}`);

export type ProfileValues = {
  appName: string;
  /** A newly chosen logo. Null keeps the one in use. */
  logo: File | null;
  tradingName: string;
  legalName: string;
  gstin: string;
  pan: string;
  state: string;
  phone: string;
  email: string;
  address: string;
  advancePercent: string;
  discountLimitPercent: string;
  gstRatePercent: string;
  sacCode: string;
  lutNumber: string;
};

export function profileValues(profile: BusinessProfile): ProfileValues {
  return {
    appName: profile.appName,
    logo: null,
    tradingName: profile.tradingName,
    legalName: profile.legalName,
    gstin: profile.gstin,
    pan: profile.pan,
    state: profile.state,
    phone: profile.phone,
    email: profile.email,
    address: profile.address,
    advancePercent: String(profile.advancePercent),
    discountLimitPercent: String(profile.discountLimitPercent),
    gstRatePercent: String(profile.gstRatePercent),
    sacCode: profile.sacCode,
    lutNumber: profile.lutNumber,
  };
}

const percent = (text: string) => text.trim() !== "" && Number.isFinite(Number(text)) && Number(text) >= 0 && Number(text) <= 100;

export function checkProfile(values: ProfileValues): Record<string, string> {
  const errors: Record<string, string> = {};
  if (!values.appName.trim()) errors.appName = "Enter the application name.";
  if (values.logo && (values.logo.size === 0 || values.logo.size > 2 * 1024 * 1024)) errors.logo = "The logo must be 2 MB or smaller, and not empty.";
  if (!values.tradingName.trim()) errors.tradingName = "Enter the trading name.";
  if (!values.legalName.trim()) errors.legalName = "Enter the legal name.";
  if (!/^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$/.test(values.gstin.trim().toUpperCase())) errors.gstin = "Enter a 15-character GSTIN like 33AAKCK7310M1Z4.";
  if (!/^[A-Z]{5}[0-9]{4}[A-Z]$/.test(values.pan.trim().toUpperCase())) errors.pan = "Enter a 10-character PAN like AAKCK7310M.";
  if (!values.state) errors.state = "Choose a state.";
  if (!/^\+?\d[\d\s-]{7,19}$/.test(values.phone.trim())) errors.phone = "Enter a phone number like +91 422 555 0142.";
  if (!/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(values.email.trim())) errors.email = "Enter an email address like accounts@company.com.";
  if (!values.address.trim()) errors.address = "Enter the address.";
  if (!percent(values.advancePercent) || !Number.isInteger(Number(values.advancePercent))) errors.advancePercent = "Enter a whole percentage from 0 to 100.";
  if (!percent(values.discountLimitPercent)) errors.discountLimitPercent = "Enter a percentage from 0 to 100.";
  if (!percent(values.gstRatePercent)) errors.gstRatePercent = "Enter a percentage from 0 to 100.";
  if (!values.sacCode.trim()) errors.sacCode = "Enter the SAC code.";
  if (!values.lutNumber.trim()) errors.lutNumber = "Enter the LUT number.";
  return errors;
}

export function profilePayload(values: Omit<ProfileValues, "logo">) {
  return {
    ...values,
    advancePercent: Number(values.advancePercent),
    discountLimitPercent: Number(values.discountLimitPercent),
    gstRatePercent: Number(values.gstRatePercent),
  };
}
