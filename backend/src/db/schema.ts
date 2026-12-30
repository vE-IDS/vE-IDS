import { pgTable, serial, integer, text, timestamp, unique } from 'drizzle-orm/pg-core';

export const task = pgTable('task', {
  id: serial('id').primaryKey(),
  title: text('title').notNull(),
  priority: integer('priority').notNull().default(1),
});

export const users = pgTable('users', {
  id: serial('id').primaryKey(),
  cid: text('cid').unique().notNull(),
  firstName: text('first_name').notNull(),
  lastName: text('last_name').notNull(),
  email: text('email').notNull(),
  rating: integer('rating').notNull(),
});

export const sessions = pgTable('sessions', {
  hash: text('hash').primaryKey(),
  userId: integer('user_id')
    .notNull()
    .references(() => users.id, { onDelete: 'cascade' }),
  expires: timestamp('expires', { withTimezone: true }).notNull(),
});

export const panelLayouts = pgTable('panel_layouts', 
  {
  id: serial('id').primaryKey(),
  layoutName: text('layout_name').notNull(),
  userId: integer('user_id')
    .notNull()
    .references(() => users.id, {onDelete: 'cascade'}) 
},
(t) => [
  unique().on(t.layoutName, t.userId)
])